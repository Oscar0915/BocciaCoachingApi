using BocciaCoaching.Infrastructure.Auth;
using BocciaCoaching.Models.DTO.Auth;
using BocciaCoaching.Models.DTO.General;
using BocciaCoaching.Models.DTO.Notification;
using BocciaCoaching.Models.DTO.User;
using BocciaCoaching.Models.DTO.User.Atlhete;
using BocciaCoaching.Repositories.Interfaces;
using BocciaCoaching.Services.Interfaces;
using BocciaCoaching.Services.Notifications;
using BocciaCoaching.Services.Organizations;
using BocciaCoaching.Utils;
using FirebaseAdmin.Auth;
using System.Security.Cryptography;

namespace BocciaCoaching.Services
{
    public class UserService: IUserService
    {
        private readonly IUserRepository _repository;
        private readonly INotificationService _notificationService;
        private readonly IFirebaseAuthenticationService _firebaseAuthenticationService;
        private readonly ITeamInvitationService _teamInvitations;
        private readonly IOrganizationService? _organizations;

        public UserService(
            IUserRepository repository,
            INotificationService notificationService,
            IFirebaseAuthenticationService firebaseAuthenticationService,
            ITeamInvitationService teamInvitations,
            IOrganizationService? organizations = null,
            BocciaCoaching.Services.Competitions.ICompetitionService? competitions = null)
        {
            _competitions = competitions;
            _repository = repository;
            _notificationService = notificationService;
            _firebaseAuthenticationService = firebaseAuthenticationService;
            _teamInvitations = teamInvitations;
            _organizations = organizations;
        }

        /// <summary>ES: Para unir las convocatorias hechas antes de que el atleta tuviera cuenta.</summary>
        private readonly BocciaCoaching.Services.Competitions.ICompetitionService? _competitions;

        /// <summary>
        /// ES: Rol con que se puede crear una cuenta: entrenador o atleta; equipo biomédico solo si una
        /// entidad invitó ese correo a su equipo biomédico. Devuelve el mensaje de error, si lo hay.
        /// </summary>
        private async Task<string?> CheckRegistrationRoleAsync(Guid rol, string? email)
        {
            if (rol == RoleIds.Coach || rol == RoleIds.Athlete) return null;
            if (rol != RoleIds.Biomedical) return "El rol debe ser entrenador o atleta";
            return _organizations != null && await _organizations.HasPendingBiomedInvitationAsync(email)
                ? null
                : "Ese correo no tiene una invitación al equipo biomédico. Pídele a la entidad que te invite con este correo.";
        }

        public async Task<ResponseContract<bool>> AddUser(InfoUserRegisterDto userDto)
        {
            // El registro público solo permite entrenador o atleta (o equipo biomédico con invitación):
            // nadie puede auto-asignarse Admin.
            userDto.Email = (userDto.Email ?? string.Empty).Trim();
            if (await CheckRegistrationRoleAsync(userDto.Rol, userDto.Email) is { } roleError)
                return ResponseContract<bool>.Fail(roleError);
            userDto.Name = (userDto.Name ?? string.Empty).Trim();
            if (!IsValidEmail(userDto.Email))
                return ResponseContract<bool>.Fail("El correo electrónico no es válido");
            if (userDto.Name.Length < 2)
                return ResponseContract<bool>.Fail("El nombre es requerido");

            var passwordError = PasswordPolicy.Validate(userDto.Password);
            if (passwordError != null)
                return ResponseContract<bool>.Fail(passwordError);

            var category = NormalizeRegistrationCategory(userDto.Rol == RoleIds.Biomedical ? null : userDto.Category, userDto.Rol);
            if (!category.Success)
                return ResponseContract<bool>.Fail(category.Message);
            userDto.Category = category.Data;

            var result = await _repository.AddUser(userDto);
            // Invitaciones a equipos que le enviaron a este correo (o la del enlace): pasan a sus notificaciones.
            if (result.Success)
                await _teamInvitations.ClaimForNewAccountAsync(userDto.Email, userDto.InviteToken);
            // Equipo biomédico: entra directo a la entidad que lo invitó.
            if (result.Success && userDto.Rol == RoleIds.Biomedical && _organizations != null)
                await _organizations.ClaimBiomedInvitationsAsync(userDto.Email);
            // Competencias a las que lo convocaron sin cuenta (por correo) o donde podría estar (por nombre).
            if (result.Success && _competitions != null)
                await _competitions.OnAccountCreatedAsync(userDto.Email);
            return result;
        }

        
        public async Task<ResponseContract<IEnumerable<InfoBasicUserDto>>> GetAllAsync()
        {
            return await _repository.GetAllAsync();
        }

        public async Task<ResponseContract<InfoBasicUserDto>> GetByIdAsync(Guid id)
        {
            return await _repository.GetByIdAsync(id);
        }

        public async Task<ResponseContract<LoginResponseDto>> Login(LoginRequestDto loginDto)
        {
            return await _repository.Login(loginDto);
        }

        public async Task<ResponseContract<LoginResponseDto>> LoginWithGoogle(FirebaseLoginRequestDto loginDto)
        {
            var verification = await VerifyGoogleIdentity(loginDto.IdToken);
            if (!verification.Success)
                return ResponseContract<LoginResponseDto>.Fail(verification.Message);

            return await _repository.LoginWithEmailAsync(verification.Data.Email);
        }

        public async Task<ResponseContract<GoogleEmailVerificationDto>> VerifyGoogleEmail(FirebaseLoginRequestDto request)
        {
            var verification = await VerifyGoogleIdentity(request.IdToken);
            if (!verification.Success)
                return ResponseContract<GoogleEmailVerificationDto>.Fail(verification.Message);

            return ResponseContract<GoogleEmailVerificationDto>.Ok(new GoogleEmailVerificationDto
            {
                Email = verification.Data.Email,
                EmailVerified = true
            }, "Correo de Google verificado");
        }

        public async Task<ResponseContract<bool>> RegisterWithGoogle(GoogleRegisterRequestDto request)
        {
            if (string.IsNullOrWhiteSpace(request.Name))
                return ResponseContract<bool>.Fail("El nombre es requerido");

            if (request.Rol != RoleIds.Coach && request.Rol != RoleIds.Athlete && request.Rol != RoleIds.Biomedical)
                return ResponseContract<bool>.Fail("El rol debe ser entrenador o atleta");

            var category = NormalizeRegistrationCategory(request.Rol == RoleIds.Biomedical ? null : request.Category, request.Rol);
            if (!category.Success)
                return ResponseContract<bool>.Fail(category.Message);

            var verification = await VerifyGoogleIdentity(request.IdToken);
            if (!verification.Success)
                return ResponseContract<bool>.Fail(verification.Message);
            if (await CheckRegistrationRoleAsync(request.Rol, verification.Data.Email) is { } roleError)
                return ResponseContract<bool>.Fail(roleError);

            var result = await _repository.AddUser(new InfoUserRegisterDto
            {
                Email = verification.Data.Email,
                Name = request.Name.Trim(),
                FirstName = request.FirstName,
                LastName = request.LastName,
                Region = request.Region,
                CountryCode = request.CountryCode,
                Rol = request.Rol,
                Category = category.Data,
                AcceptTerms = request.AcceptTerms,
                // El esquema exige un hash; esta clave aleatoria no se entrega al cliente.
                Password = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32))
            });
            if (result.Success)
                await _teamInvitations.ClaimForNewAccountAsync(verification.Data.Email, request.InviteToken);
            if (result.Success && request.Rol == RoleIds.Biomedical && _organizations != null)
                await _organizations.ClaimBiomedInvitationsAsync(verification.Data.Email);
            if (result.Success && _competitions != null)
                await _competitions.OnAccountCreatedAsync(verification.Data.Email);
            return result;
        }

        private static readonly string[] KnownCategories = ["BC1", "BC2", "BC3", "BC4"];

        private static bool IsValidEmail(string email) =>
            email.Length <= 254 &&
            System.Text.RegularExpressions.Regex.IsMatch(email, @"^[^@\s]+@[^@\s]+\.[^@\s]{2,}$");

        /// <summary>
        /// ES: Categoría del registro. El atleta compite en una sola (BC1…BC4); el entrenador puede
        /// indicar varias ("BC1,BC3") o ninguna. Devuelve null cuando no se indicó ninguna.
        /// </summary>
        private static ResponseContract<string?> NormalizeRegistrationCategory(string? raw, Guid rol)
        {
            var tokens = (raw ?? string.Empty)
                .Split(new[] { ',', ';', ' ', '/' }, StringSplitOptions.RemoveEmptyEntries)
                .Select(t => t.Trim().ToUpperInvariant())
                .Distinct()
                .ToList();
            if (tokens.Count == 0)
                return ResponseContract<string?>.Ok(null);
            if (tokens.Any(t => !KnownCategories.Contains(t)))
                return ResponseContract<string?>.Fail("La categoría debe ser BC1, BC2, BC3 o BC4.");
            if (rol == RoleIds.Athlete && tokens.Count > 1)
                return ResponseContract<string?>.Fail("Un atleta compite en una sola categoría.");
            return ResponseContract<string?>.Ok(string.Join(",", tokens.OrderBy(t => Array.IndexOf(KnownCategories, t))));
        }

        private async Task<ResponseContract<FirebaseIdentity>> VerifyGoogleIdentity(string idToken)
        {
            if (string.IsNullOrWhiteSpace(idToken))
                return ResponseContract<FirebaseIdentity>.Fail("El token de Firebase es requerido");

            try
            {
                var identity = await _firebaseAuthenticationService.VerifyIdTokenAsync(idToken);
                if (identity.SignInProvider != "google.com")
                    return ResponseContract<FirebaseIdentity>.Fail("El token debe provenir de un inicio de sesión con Google");

                if (!identity.EmailVerified)
                    return ResponseContract<FirebaseIdentity>.Fail("El email de Google debe estar verificado");

                return ResponseContract<FirebaseIdentity>.Ok(identity);
            }
            catch (FirebaseAuthException)
            {
                return ResponseContract<FirebaseIdentity>.Fail("El token de Firebase no es válido o ha expirado");
            }
            catch (ArgumentException)
            {
                return ResponseContract<FirebaseIdentity>.Fail("El token de Firebase no es válido");
            }
            catch (InvalidOperationException)
            {
                return ResponseContract<FirebaseIdentity>.Fail(
                    "La autenticación con Firebase no está configurada correctamente");
            }
        }

        public async Task<ResponseContract<Guid>> RegistrarAtleta(AtlheteInfoSave atlheteInfoSave)
        {
            var result = await _repository.RegistrarAtleta(atlheteInfoSave);
            
            if (result.Success && result.Data != Guid.Empty)
            {
                // Crear notificación de bienvenida para el atleta recién creado
                var notificationMessage = new RequestCreateNotificationMessageDto
                {
                    NotificationTypeId = WellKnownIds.NotificationTypeGeneral,
                    ReceiverId = result.Data,
                    SenderId = atlheteInfoSave.CoachId,
                    Message = "Bienvenido a Boccia Coaching. Tu entrenador te dará tus datos de acceso; al entrar por primera vez deberás cambiar la contraseña.",
                    Status = true
                };
                
                await _notificationService.CreateMessage(notificationMessage);

                // Si se proporciona un TeamId, enviar invitación de equipo
                if (atlheteInfoSave.TeamId.HasValue && atlheteInfoSave.TeamId.Value != Guid.Empty)
                {
                    var teamInvitation = new RequestCreateNotificationMessageDto
                    {
                        NotificationTypeId = WellKnownIds.NotificationTypeTeamInvitation, // Tipo 2 para invitaciones de equipo
                        ReceiverId = result.Data,
                        SenderId = atlheteInfoSave.CoachId,
                        Message = "Has sido invitado a unirte al equipo. ¡Acepta la invitación para formar parte del equipo!",
                        ReferenceId = atlheteInfoSave.TeamId.Value,
                        Status = true
                    };
                    
                    await _notificationService.CreateMessage(teamInvitation);
                }
            }
            
            return result;
        }


        public async Task<ResponseContract<ValidateEmailDto>> ValidateEmail(ValidateEmailDto email)
        {
            return await _repository.ValidateEmail(email);
        }

        public async Task<ResponseContract<List<AtlheteInfo>>> GetAthleteForName(SearchDataAthleteDto user)
        {
            var responseInfoAthletes = new List<AtlheteInfo>();
            var dataAthletes= await _repository.GetUserForName(user);

            if (dataAthletes.Success && dataAthletes.Data != null && dataAthletes.Data.Count > 0)
            {
                foreach (var atlhete in dataAthletes.Data)
                {
                    AtlheteInfo atlheteInfo = new AtlheteInfo();
                    atlheteInfo.AthleteId = atlhete.UserId;
                    atlheteInfo.Name = atlhete.FirstName  + " " + atlhete.LastName;
                    responseInfoAthletes.Add(atlheteInfo);
                }
                
                return ResponseContract<List<AtlheteInfo>>.Ok(
                    responseInfoAthletes,
                    "Búsqueda realizada satisfactoriamente"
                );
            }
            
            return ResponseContract<List<AtlheteInfo>>.Fail("No se encontraron atletas");
        }

        public async Task<ResponseContract<bool>> SetPasswordWithGoogleAsync(Guid userId, string idToken, string newPassword)
        {
            var verification = await VerifyGoogleIdentity(idToken);
            if (!verification.Success)
                return ResponseContract<bool>.Fail(verification.Message);

            var me = await _repository.GetByIdAsync(userId);
            var email = me.Data?.Email?.Trim();
            if (!me.Success || string.IsNullOrEmpty(email))
                return ResponseContract<bool>.Fail("Usuario no encontrado");

            if (!string.Equals(email, verification.Data.Email.Trim(), StringComparison.OrdinalIgnoreCase))
                return ResponseContract<bool>.Fail($"Esa cuenta de Google no es la de tu usuario. Elige {email}.");

            var result = await _repository.ResetPassword(new ResetPasswordDto { Email = email, NewPassword = newPassword });
            return result.Success ? ResponseContract<bool>.Ok(true, "Contraseña guardada") : result;
        }

        public async Task<ResponseContract<bool>> UpdatePassword(UpdatePasswordDto updatePasswordDto)
        {
            // Cambiar la contraseña exige identificar al usuario y conocer la actual.
            // (El restablecimiento sin contraseña actual va por ResetPassword con token del correo.)
            if (updatePasswordDto.UserId == Guid.Empty)
                return ResponseContract<bool>.Fail("Debe proporcionar el usuario.");

            if (string.IsNullOrWhiteSpace(updatePasswordDto.CurrentPassword))
                return ResponseContract<bool>.Fail("La contraseña actual es requerida.");

            if (!string.IsNullOrWhiteSpace(updatePasswordDto.Email))
                updatePasswordDto.Email = updatePasswordDto.Email.Trim();

            return await _repository.UpdatePassword(updatePasswordDto);
        }

        public async Task<ResponseContract<bool>> UpdateUserInfo(UpdateUserInfoDto updateUserInfoDto)
        {
            return await _repository.UpdateUserInfo(updateUserInfoDto);
        }

        public async Task<ResponseContract<bool>> ResetPassword(ResetPasswordDto resetPasswordDto)
        {
            if (string.IsNullOrWhiteSpace(resetPasswordDto.Email))
                return ResponseContract<bool>.Fail("El email es requerido");

            resetPasswordDto.Email = resetPasswordDto.Email.Trim();

            return await _repository.ResetPassword(resetPasswordDto);
        }

        public async Task<ResponseContract<string?>> UpdateUserImageAsync(Guid userId, string imageUrl)
        {
            return await _repository.UpdateUserImageAsync(userId, imageUrl);
        }
    }
}
