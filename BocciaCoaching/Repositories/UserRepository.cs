﻿﻿﻿using BocciaCoaching.Repositories.Subscriptions;
using BocciaCoaching.Data;
using BocciaCoaching.Models.DTO.Auth;
using BocciaCoaching.Models.DTO.General;
using BocciaCoaching.Models.DTO.User;
using BocciaCoaching.Models.DTO.User.Atlhete;
using BocciaCoaching.Models.Entities;
using BocciaCoaching.Repositories.Interfaces;
using BocciaCoaching.Utils;
using Microsoft.EntityFrameworkCore;

namespace BocciaCoaching.Repositories
{
    public class UserRepository(ApplicationDbContext context, BocciaCoaching.Services.ImageStore? imageStore = null) : IUserRepository
    {
        // Valores por defecto para los datos del usuario
        private const string DefaultRegion = "No especificada";
        private const string DefaultName = "Usuario";

        public async Task<ResponseContract<bool>> AddUser(InfoUserRegisterDto userDto)
        {
            try
            {
                // Validar que el correo no exista previamente
                var existingUser = await GetUserByEmailAsync(userDto.Email);
                if (existingUser != null)
                    return ResponseContract<bool>.Fail("Ya existe un usuario con ese email");

                string passwordHash = BCrypt.Net.BCrypt.HashPassword(userDto.Password);

                // País del catálogo ISO 3166-1 (por código o reconociendo el texto de Region).
                var (place, _) = BocciaCoaching.Services.Geo.GeoCatalog.Current!.Normalize(
                    userDto.CountryCode, null, null, null, countryText: userDto.Region);

                // Nombres y apellidos: como llegan por separado o, si viene un solo texto, separados.
                var first = userDto.FirstName?.Trim();
                var last = userDto.LastName?.Trim();
                if (string.IsNullOrEmpty(first))
                    (first, last) = BocciaCoaching.Utils.PersonName.Split(userDto.Name);
                var user = new User
                {
                    Email = userDto.Email,
                    Password = passwordHash,
                    Country = place.CountryName ?? (string.IsNullOrWhiteSpace(userDto.Region) ? DefaultRegion : userDto.Region),
                    CountryCode = place.CountryCode,
                    FirstName = string.IsNullOrEmpty(first) ? DefaultName : first,
                    LastName = string.IsNullOrEmpty(last) ? null : last,
                    Category = string.IsNullOrWhiteSpace(userDto.Category) ? null : userDto.Category,
                    TermsAcceptedAt = userDto.AcceptTerms ? DateTime.UtcNow : null,
                    CreatedAt = DateTime.UtcNow,
                };

                await context.Users.AddAsync(user);

                var athlete = new UserRol
                {
                    RolId = userDto.Rol,
                    User = user
                };

                await context.UserRoles.AddAsync(athlete);
                // Todo usuario nuevo empieza con el plan por defecto (Free).
                await DefaultPlanAssigner.AttachAsync(context, user, [userDto.Rol]);
                await context.SaveChangesAsync();

                return ResponseContract<bool>.Ok(true, "Usuario creado exitosamente");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error en AddUser: {ex.Message}");
                return ResponseContract<bool>.Fail("Error al crear usuario. Intenta nuevamente.");
            }
        }

        public async Task<ResponseContract<IEnumerable<InfoBasicUserDto>>> GetAllAsync()
        {
            try
            {
                var usersData = await context.Users.ToListAsync();
                var infoUser = usersData.Select(u => new InfoBasicUserDto
                {
                    Name = u.FirstName
                }).ToList();

                return ResponseContract<IEnumerable<InfoBasicUserDto>>.Ok(infoUser, "Usuarios obtenidos exitosamente");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error en GetAllAsync: {ex.Message}");
                return ResponseContract<IEnumerable<InfoBasicUserDto>>.Fail("Error al obtener usuarios. Intenta nuevamente.");
            }
        }

        public async Task<ResponseContract<InfoBasicUserDto>> GetByIdAsync(Guid id)
        {
            try
            {
                var user = await context.Users.FindAsync(id);
                
                if (user == null)
                    return ResponseContract<InfoBasicUserDto>.Fail("Usuario no encontrado");

                var infoUser = new InfoBasicUserDto
                {
                    Name = user.FirstName
                };

                return ResponseContract<InfoBasicUserDto>.Ok(infoUser, "Usuario obtenido exitosamente");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error en GetByIdAsync: {ex.Message}");
                return ResponseContract<InfoBasicUserDto>.Fail("Error al obtener usuario. Intenta nuevamente.");
            }
        }

        private async Task<User?> GetUserByEmailAsync(string email)
        {
            return await context.Users
                .Select(u => new User
                {
                    UserId = u.UserId,
                    Dni = u.Dni,
                    FirstName = u.FirstName ?? string.Empty,
                    LastName = u.LastName ?? string.Empty,
                    Email = u.Email ?? string.Empty,
                    Password = u.Password ?? string.Empty,
                    Address = u.Address,
                    Country = u.Country,
                    CountryCode = u.CountryCode,
                    SubdivisionCode = u.SubdivisionCode,
                    MunicipalityCode = u.MunicipalityCode,
                    City = u.City,
                    Image = u.Image,
                    Category = u.Category,
                    Seniority = u.Seniority,
                    BirthDate = u.BirthDate,
                    Gender = u.Gender,
                    DocumentType = u.DocumentType,
                    Phone = u.Phone,
                    EmergencyContactName = u.EmergencyContactName,
                    EmergencyContactPhone = u.EmergencyContactPhone,
                    DominantHand = u.DominantHand,
                    HeightCm = u.HeightCm,
                    WeightKg = u.WeightKg,
                    ShirtSize = u.ShirtSize,
                    JacketSize = u.JacketSize,
                    PantsSize = u.PantsSize,
                    ShoeSize = u.ShoeSize,
                    SizeNotes = u.SizeNotes,
                    SportAssistant = u.SportAssistant,
                    Club = u.Club,
                    Status = u.Status,
                    CreatedAt = u.CreatedAt,
                    UpdatedAt = u.UpdatedAt
                })
                .FirstOrDefaultAsync(u => u.Email == email);
        }

        /// <summary>
        /// Método para iniciar sesión 
        /// </summary>
        /// <returns></returns>
        /// <summary>ES: Intentos fallidos seguidos antes de bloquear la cuenta.</summary>
        public const int MaxFailedLogins = 5;

        /// <summary>ES: Minutos de bloqueo tras <see cref="MaxFailedLogins"/> fallos.</summary>
        public const int LockoutMinutes = 15;

        public const string AccountLockedMessage =
            "Demasiados intentos fallidos. Por seguridad espera 15 minutos o restablece tu contraseña.";

        public async Task<ResponseContract<LoginResponseDto>> Login(LoginRequestDto loginDto)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(loginDto.Email) || string.IsNullOrWhiteSpace(loginDto.Password))
                    return ResponseContract<LoginResponseDto>.Fail("El email y la contraseña son requeridos");

                var user = await GetUserByEmailAsync(loginDto.Email);
                if (user == null) 
                    return ResponseContract<LoginResponseDto>.Fail("Usuario no encontrado");

                // Bloqueo temporal por intentos fallidos (además del límite por IP).
                var now = DateTime.UtcNow;
                if (user.LockoutUntil is { } until && until > now)
                    return ResponseContract<LoginResponseDto>.Fail(AccountLockedMessage);

                // Verificar contraseña
                bool validPassword = !string.IsNullOrEmpty(user.Password) && BCrypt.Net.BCrypt.Verify(loginDto.Password, user.Password);
                if (!validPassword)
                {
                    user.FailedLoginCount++;
                    if (user.FailedLoginCount >= MaxFailedLogins)
                    {
                        user.LockoutUntil = now.AddMinutes(LockoutMinutes);
                        user.FailedLoginCount = 0;
                    }
                    await context.SaveChangesAsync();
                    return ResponseContract<LoginResponseDto>.Fail(
                        user.LockoutUntil > now ? AccountLockedMessage : "Contraseña incorrecta");
                }

                if (user.FailedLoginCount != 0 || user.LockoutUntil != null)
                {
                    user.FailedLoginCount = 0;
                    user.LockoutUntil = null;
                    await context.SaveChangesAsync();
                }

                return await CreateLoginResponseAsync(user);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error en Login: {ex.Message}");
                return ResponseContract<LoginResponseDto>.Fail("Error al iniciar sesión. Intenta nuevamente.");
            }
        }

        public async Task<ResponseContract<LoginResponseDto>> LoginWithEmailAsync(string email)
        {
            if (string.IsNullOrWhiteSpace(email))
                return ResponseContract<LoginResponseDto>.Fail("El email es requerido");

            try
            {
                var user = await GetUserByEmailAsync(email.Trim());
                return user == null
                    ? ResponseContract<LoginResponseDto>.Fail("Usuario no encontrado")
                    : await CreateLoginResponseAsync(user);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error en LoginWithEmailAsync: {ex.Message}");
                return ResponseContract<LoginResponseDto>.Fail("Error al iniciar sesión. Intenta nuevamente.");
            }
        }

        private async Task<ResponseContract<LoginResponseDto>> CreateLoginResponseAsync(User user)
        {
            var roles = await context.UserRoles
                .Where(x => x.UserId == user.UserId)
                .ToListAsync();

            if (roles.Count == 0)
                return ResponseContract<LoginResponseDto>.Fail("Usuario sin roles asignados");

            var response = new LoginResponseDto
            {
                UserId = user.UserId,
                Dni = user.Dni,
                FirstName = user.FirstName,
                LastName = user.LastName,
                Email = user.Email,
                Address = user.Address,
                Country = user.Country,
                CountryCode = user.CountryCode,
                SubdivisionCode = user.SubdivisionCode,
                MunicipalityCode = user.MunicipalityCode,
                City = user.City,
                SubdivisionName = BocciaCoaching.Services.Geo.GeoCatalog.Current?.Subdivision(user.SubdivisionCode)?.Name,
                MunicipalityName = BocciaCoaching.Services.Geo.GeoCatalog.Current?.Municipality(user.MunicipalityCode)?.Name,
                Image = user.Image,
                Category = user.Category,
                Seniority = user.Seniority,
                BirthDate = user.BirthDate,
                Gender = user.Gender,
                DocumentType = user.DocumentType,
                Phone = user.Phone,
                EmergencyContactName = user.EmergencyContactName,
                EmergencyContactPhone = user.EmergencyContactPhone,
                DominantHand = user.DominantHand,
                HeightCm = user.HeightCm,
                WeightKg = user.WeightKg,
                ShirtSize = user.ShirtSize,
                JacketSize = user.JacketSize,
                PantsSize = user.PantsSize,
                ShoeSize = user.ShoeSize,
                SizeNotes = user.SizeNotes,
                SportAssistant = user.SportAssistant,
                Club = user.Club,
                Status = user.Status,
                // Rol de la app: Entrenador o Atleta antes que los del back office (Soporte, Moderador),
                // para que un entrenador que también modera siga entrando como entrenador.
                RolId = roles.OrderBy(r => r.RolId == RoleIds.Coach ? 0 : r.RolId == RoleIds.Athlete ? 1 : r.RolId == RoleIds.Admin ? 2 : 3)
                    .First().RolId,
                CreatedAt = user.CreatedAt,
                UpdatedAt = user.UpdatedAt
            };

            return ResponseContract<LoginResponseDto>.Ok(response, "Login exitoso");
        }

        /// <summary>
        /// Registrar atleta
        /// </summary>
        /// <param name="atlheteInfoSave"></param>
        /// <returns></returns>
        public async Task<ResponseContract<Guid>> RegistrarAtleta(AtlheteInfoSave atlheteInfoSave)
        {
            try
            {
                // La contraseña la define el entrenador (o se genera una aleatoria si no la envía).
                // Como el entrenador la conoce, el atleta debe cambiarla en su primer ingreso.
                var initialPassword = string.IsNullOrWhiteSpace(atlheteInfoSave.Password)
                    ? BocciaCoaching.Infrastructure.Auth.PasswordPolicy.GenerateTemporary()
                    : atlheteInfoSave.Password;
                if (BocciaCoaching.Infrastructure.Auth.PasswordPolicy.Validate(initialPassword) is { } policyError)
                    return ResponseContract<Guid>.Fail(policyError);
                if (await GetUserByEmailAsync(atlheteInfoSave.Email ?? string.Empty) != null)
                    return ResponseContract<Guid>.Fail("Ya existe un usuario con ese email");
                string passwordHash = BCrypt.Net.BCrypt.HashPassword(initialPassword);

                var user = new User
                {
                    FirstName = atlheteInfoSave.FirstName,
                    Email = atlheteInfoSave.Email,
                    Dni = atlheteInfoSave.Dni,
                    LastName = atlheteInfoSave.LastName,
                    Address = atlheteInfoSave.Address,
                    Seniority = atlheteInfoSave.Seniority,
                    Status = atlheteInfoSave.Status,
                    CreatedAt = DateTime.UtcNow,
                    Password = passwordHash,
                    MustChangePassword = true,
                };

                await context.Users.AddAsync(user);
                await context.SaveChangesAsync();

                var athlete = new UserRol
                {
                    RolId = RoleIds.Athlete,
                    UserId = user.UserId
                };

                await context.UserRoles.AddAsync(athlete);
                // Todo usuario nuevo empieza con el plan por defecto (Free).
                await DefaultPlanAssigner.AttachAsync(context, user, [RoleIds.Athlete]);
                await context.SaveChangesAsync();

                return ResponseContract<Guid>.Ok(user.UserId, "Atleta registrado exitosamente");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error en RegistrarAtleta: {ex.Message}");
                return ResponseContract<Guid>.Fail("Error al registrar atleta. Intenta nuevamente.");
            }
        }

        public async Task<ResponseContract<ValidateEmailDto>> ValidateEmail(ValidateEmailDto email)
        {
            try
            {
                var isAvailable = await GetUserByEmailAsync(email.Email);

                if (isAvailable != null)
                    return ResponseContract<ValidateEmailDto>.Fail(
                        "Email no disponible"
                    );

                return ResponseContract<ValidateEmailDto>.Ok(
                    new ValidateEmailDto { Email = email.Email }, 
                    "Email disponible"
                );
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error en ValidateEmail: {ex.Message}");
                return ResponseContract<ValidateEmailDto>.Fail("Error al validar email. Intenta nuevamente.");
            }
        }

        /// <summary>
        /// Obtener usuario por correo electrónico
        /// </summary>
        public async Task<ResponseContract<User>> GetUserByEmail(string email)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(email))
                    return ResponseContract<User>.Fail("El email es requerido");

                var user = await GetUserByEmailAsync(email);
                
                if (user == null)
                    return ResponseContract<User>.Fail("Usuario no encontrado con ese email");

                return ResponseContract<User>.Ok(user, "Usuario encontrado");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error en GetUserByEmail: {ex.Message}");
                return ResponseContract<User>.Fail("Error al buscar usuario. Intenta nuevamente.");
            }
        }

        /// <summary>
        /// Método para la busqueda de los atletas por nombre
        /// </summary>
        /// <param name="user"></param>
        /// <returns></returns>
        public async Task<ResponseContract<List<User>>> GetUserForName(SearchDataAthleteDto user)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(user?.FirstName))
                    return ResponseContract<List<User>>.Fail("Debe proporcionar un nombre para la búsqueda.");

                var userInfo = await (from u in context.Users
                        join tu in context.TeamsUsers on u.UserId equals tu.UserId
                        join ur in context.UserRoles on u.UserId equals ur.UserId
                        where u.FirstName != null
                              && EF.Functions.Like(u.FirstName, $"%{user.FirstName}%")
                              && tu.TeamId == user.TeamId
                              && ur.RolId == RoleIds.Athlete
                        select u)
                    .Distinct()
                    .ToListAsync();


                return ResponseContract<List<User>>.Ok(userInfo, "Búsqueda realizada satisfactoriamente");
            }
            catch (Exception e)
            {
                Console.WriteLine(e);
                return ResponseContract<List<User>>.Fail("Ocurrió un error realizando la búsqueda");
            }
        }

        public async Task<ResponseContract<bool>> UpdatePassword(UpdatePasswordDto updatePasswordDto)
        {
            try
            {
                var isPasswordRecovery = updatePasswordDto.UserId == Guid.Empty;
                if (isPasswordRecovery && string.IsNullOrWhiteSpace(updatePasswordDto.Email))
                    return ResponseContract<bool>.Fail("El email es requerido para recuperar la contraseña");

                var user = isPasswordRecovery
                    ? await context.Users.FirstOrDefaultAsync(u => u.Email == updatePasswordDto.Email)
                    : await context.Users.FirstOrDefaultAsync(u => u.UserId == updatePasswordDto.UserId);
                
                if (user == null)
                {
                    return ResponseContract<bool>.Fail("Usuario no encontrado");
                }

                if (!isPasswordRecovery &&
                    !BCrypt.Net.BCrypt.Verify(updatePasswordDto.CurrentPassword, user.Password ?? string.Empty))
                {
                    return ResponseContract<bool>.Fail("La contraseña actual es incorrecta");
                }

                // Hashear la nueva contraseña
                string newPasswordHash = BCrypt.Net.BCrypt.HashPassword(updatePasswordDto.NewPassword);
                
                // Actualizar la contraseña
                user.Password = newPasswordHash;
                user.UpdatedAt = DateTime.Now;
                
                context.Users.Update(user);
                await context.SaveChangesAsync();

                return ResponseContract<bool>.Ok(true, "Contraseña actualizada exitosamente");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error en UpdatePassword: {ex.Message}");
                return ResponseContract<bool>.Fail("Error al actualizar la contraseña. Intenta nuevamente.");
            }
        }

        /// <summary>
        /// Restablecer la contraseña de un usuario a partir de su email (recuperación de contraseña)
        /// </summary>
        public async Task<ResponseContract<bool>> ResetPassword(ResetPasswordDto resetPasswordDto)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(resetPasswordDto.Email))
                    return ResponseContract<bool>.Fail("El email es requerido");

                var user = await context.Users.FirstOrDefaultAsync(u => u.Email == resetPasswordDto.Email.Trim());
                if (user == null)
                    return ResponseContract<bool>.Fail("Usuario no encontrado");

                user.Password = BCrypt.Net.BCrypt.HashPassword(resetPasswordDto.NewPassword);
                // Restablecer la contraseña quita el bloqueo por intentos fallidos.
                user.FailedLoginCount = 0;
                user.LockoutUntil = null;
                user.UpdatedAt = DateTime.Now;

                context.Users.Update(user);
                await context.SaveChangesAsync();

                return ResponseContract<bool>.Ok(true, "Contraseña restablecida exitosamente");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error en ResetPassword: {ex.Message}");
                return ResponseContract<bool>.Fail("Error al restablecer la contraseña. Intenta nuevamente.");
            }
        }

        public async Task<ResponseContract<bool>> UpdateUserInfo(UpdateUserInfoDto updateUserInfoDto)
        {
            try
            {
                // Buscar el usuario por ID
                var user = await context.Users.FirstOrDefaultAsync(u => u.UserId == updateUserInfoDto.UserId);
                
                if (user == null)
                {
                    return ResponseContract<bool>.Fail("Usuario no encontrado");
                }
                var verifiedName = (First: user.FirstName, Last: user.LastName, Dni: user.Dni, Category: user.Category);

                // Validar que el DNI sea único si se está actualizando
                if (!string.IsNullOrWhiteSpace(updateUserInfoDto.Dni) && updateUserInfoDto.Dni != user.Dni)
                {
                    var existingUserWithDni = await context.Users
                        .FirstOrDefaultAsync(u => u.Dni == updateUserInfoDto.Dni && u.UserId != updateUserInfoDto.UserId);
                    
                    if (existingUserWithDni != null)
                    {
                        return ResponseContract<bool>.Fail("Ya existe un usuario con ese DNI");
                    }
                }

                // Validar que el email sea único si se está actualizando
                if (!string.IsNullOrWhiteSpace(updateUserInfoDto.Email) && updateUserInfoDto.Email != user.Email)
                {
                    var existingUserWithEmail = await context.Users
                        .FirstOrDefaultAsync(u => u.Email == updateUserInfoDto.Email && u.UserId != updateUserInfoDto.UserId);
                    
                    if (existingUserWithEmail != null)
                    {
                        return ResponseContract<bool>.Fail("Ya existe un usuario con ese email");
                    }
                }

                // Actualizar solo los campos que no sean nulos
                if (!string.IsNullOrWhiteSpace(updateUserInfoDto.Dni))
                    user.Dni = updateUserInfoDto.Dni;
                
                if (!string.IsNullOrWhiteSpace(updateUserInfoDto.FirstName))
                    user.FirstName = updateUserInfoDto.FirstName;
                
                if (!string.IsNullOrWhiteSpace(updateUserInfoDto.LastName))
                    user.LastName = updateUserInfoDto.LastName;
                
                if (!string.IsNullOrWhiteSpace(updateUserInfoDto.Email))
                    user.Email = updateUserInfoDto.Email;
                
                if (!string.IsNullOrWhiteSpace(updateUserInfoDto.Address))
                    user.Address = updateUserInfoDto.Address;
                
                // Ubicación: con cualquier código se reemplazan los cuatro campos (se puede quitar
                // el departamento o el municipio); sin códigos se acepta el país en texto (apps viejas).
                var hasGeo = updateUserInfoDto.CountryCode != null || updateUserInfoDto.SubdivisionCode != null ||
                             updateUserInfoDto.MunicipalityCode != null;
                if (hasGeo)
                {
                    var (place, geoError) = BocciaCoaching.Services.Geo.GeoCatalog.Current!.Normalize(
                        updateUserInfoDto.CountryCode, updateUserInfoDto.SubdivisionCode,
                        updateUserInfoDto.MunicipalityCode, updateUserInfoDto.City);
                    if (geoError != null) return ResponseContract<bool>.Fail(geoError);
                    user.CountryCode = place.CountryCode;
                    user.SubdivisionCode = place.SubdivisionCode;
                    user.MunicipalityCode = place.MunicipalityCode;
                    user.City = place.City;
                    if (place.CountryName != null) user.Country = place.CountryName;
                }
                else if (!string.IsNullOrWhiteSpace(updateUserInfoDto.Country))
                {
                    var (place, _) = BocciaCoaching.Services.Geo.GeoCatalog.Current!.Normalize(
                        null, null, null, null, countryText: updateUserInfoDto.Country);
                    user.Country = place.CountryName ?? updateUserInfoDto.Country;
                    if (place.CountryCode != user.CountryCode)
                    {
                        user.CountryCode = place.CountryCode;
                        user.SubdivisionCode = null;
                        user.MunicipalityCode = null;
                    }
                }
                
                // Si la app devuelve la ruta que recibió, la foto no cambió.
                var previousImage = user.Image;
                if (!string.IsNullOrWhiteSpace(updateUserInfoDto.Image) &&
                    !BocciaCoaching.Services.ImageStore.IsPath(updateUserInfoDto.Image.Trim()))
                {
                    var (image, imageError) = await StoreImageAsync(updateUserInfoDto.Image.Trim());
                    if (imageError != null) return ResponseContract<bool>.Fail(imageError);
                    user.Image = image;
                }
                
                // Categoría: el atleta tiene una (BC1…BC4); el entrenador puede entrenar varias
                // ("BC1,BC3"). Vacío la quita; null no la cambia.
                if (updateUserInfoDto.Category != null)
                {
                    var tokens = updateUserInfoDto.Category
                        .Split(new[] { ',', ';', ' ', '/', '·' }, StringSplitOptions.RemoveEmptyEntries)
                        .Select(t => t.Trim().ToUpperInvariant())
                        .Distinct()
                        .ToList();
                    string[] known = ["BC1", "BC2", "BC3", "BC4"];
                    var isCoach = await context.UserRoles.AnyAsync(
                        ur => ur.UserId == user.UserId && ur.RolId == RoleIds.Coach);
                    if (tokens.Count > 1 && !isCoach)
                        return ResponseContract<bool>.Fail("Un atleta compite en una sola categoría.");
                    if (isCoach && tokens.Any(t => !known.Contains(t)))
                        return ResponseContract<bool>.Fail("Las categorías deben ser BC1, BC2, BC3 o BC4.");
                    user.Category = tokens.Count == 0
                        ? null
                        : string.Join(",", tokens.OrderBy(t => Array.IndexOf(known, t) is var i && i >= 0 ? i : 99));
                }
                
                // ── Datos personales y deportivos ──
                var today = DateTime.Today;
                if (updateUserInfoDto.BirthDate is { } birth)
                {
                    if (birth.Date > today.AddYears(-3) || birth.Year < 1920)
                        return ResponseContract<bool>.Fail("La fecha de nacimiento no es válida.");
                    user.BirthDate = birth.Date;
                }
                if (updateUserInfoDto.Seniority is { } since)
                {
                    if (since.Date > today)
                        return ResponseContract<bool>.Fail("La fecha de inicio en el deporte no puede ser futura.");
                    if (user.BirthDate is { } b && since.Date < b)
                        return ResponseContract<bool>.Fail("La fecha de inicio en el deporte es anterior al nacimiento.");
                    user.Seniority = since.Date;
                }

                string? Text(string? value, int max) =>
                    string.IsNullOrWhiteSpace(value) ? null : (value.Trim().Length > max ? value.Trim()[..max] : value.Trim());
                string? OneOf(string? value, params string[] allowed)
                {
                    var v = (value ?? "").Trim();
                    return allowed.FirstOrDefault(a => a.Equals(v, StringComparison.OrdinalIgnoreCase));
                }

                if (updateUserInfoDto.Gender != null)
                {
                    var g = OneOf(updateUserInfoDto.Gender, "femenino", "masculino");
                    if (g == null && updateUserInfoDto.Gender.Trim().Length > 0)
                        return ResponseContract<bool>.Fail("El sexo debe ser femenino o masculino.");
                    user.Gender = g;
                }
                if (updateUserInfoDto.DocumentType != null)
                {
                    var t = OneOf(updateUserInfoDto.DocumentType, "CC", "TI", "CE", "PA", "RC", "PPT", "OTRO");
                    if (t == null && updateUserInfoDto.DocumentType.Trim().Length > 0)
                        return ResponseContract<bool>.Fail("El tipo de documento no es válido.");
                    user.DocumentType = t;
                }
                if (updateUserInfoDto.DominantHand != null)
                {
                    var h = OneOf(updateUserInfoDto.DominantHand, "derecha", "izquierda", "ambas");
                    if (h == null && updateUserInfoDto.DominantHand.Trim().Length > 0)
                        return ResponseContract<bool>.Fail("La mano dominante debe ser derecha, izquierda o ambas.");
                    user.DominantHand = h;
                }
                if (updateUserInfoDto.Phone != null) user.Phone = Text(updateUserInfoDto.Phone, 30);

                // Tallas y medidas.
                if (updateUserInfoDto.HeightCm is { } height)
                {
                    if (height != 0 && (height < 50 || height > 250))
                        return ResponseContract<bool>.Fail("La estatura debe estar entre 50 y 250 cm.");
                    user.HeightCm = height == 0 ? null : Math.Round(height, 1);
                }
                if (updateUserInfoDto.WeightKg is { } weight)
                {
                    if (weight != 0 && (weight < 10 || weight > 250))
                        return ResponseContract<bool>.Fail("El peso debe estar entre 10 y 250 kg.");
                    user.WeightKg = weight == 0 ? null : Math.Round(weight, 1);
                }
                string? Size(string? value, int max) => Text(value, max)?.ToUpperInvariant().Replace(",", ".");
                if (updateUserInfoDto.ShirtSize != null) user.ShirtSize = Size(updateUserInfoDto.ShirtSize, 10);
                if (updateUserInfoDto.JacketSize != null) user.JacketSize = Size(updateUserInfoDto.JacketSize, 10);
                if (updateUserInfoDto.PantsSize != null) user.PantsSize = Size(updateUserInfoDto.PantsSize, 10);
                if (updateUserInfoDto.ShoeSize != null) user.ShoeSize = Size(updateUserInfoDto.ShoeSize, 6);
                if (updateUserInfoDto.SizeNotes != null) user.SizeNotes = Text(updateUserInfoDto.SizeNotes, 300);
                if (updateUserInfoDto.EmergencyContactName != null)
                    user.EmergencyContactName = Text(updateUserInfoDto.EmergencyContactName, 100);
                if (updateUserInfoDto.EmergencyContactPhone != null)
                    user.EmergencyContactPhone = Text(updateUserInfoDto.EmergencyContactPhone, 30);
                if (updateUserInfoDto.SportAssistant != null)
                    user.SportAssistant = Text(updateUserInfoDto.SportAssistant, 100);
                if (updateUserInfoDto.Club != null) user.Club = Text(updateUserInfoDto.Club, 120);
                
                if (updateUserInfoDto.Status.HasValue)
                    user.Status = updateUserInfoDto.Status;

                // Si cambió lo que se verificó (nombre, documento o categoría), pierde la insignia.
                if (user.VerifiedAt != null &&
                    (user.FirstName != verifiedName.First || user.LastName != verifiedName.Last ||
                     user.Dni != verifiedName.Dni || user.Category != verifiedName.Category))
                {
                    user.VerifiedAt = null;
                    user.VerifiedRole = null;
                    user.VerifiedSummary = null;
                }

                // Actualizar fecha de modificación
                user.UpdatedAt = DateTime.Now;
                
                context.Users.Update(user);
                await context.SaveChangesAsync();
                if (imageStore != null && previousImage != user.Image) await imageStore.DeleteAsync(previousImage);

                return ResponseContract<bool>.Ok(true, "Información de usuario actualizada exitosamente");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error en UpdateUserInfo: {ex.Message}");
                return ResponseContract<bool>.Fail("Error al actualizar la información del usuario. Intenta nuevamente.");
            }
        }

        /// <summary>ES: Sube la foto a S3 y devuelve su ruta; sin S3, o si es una URL, devuelve el mismo valor.</summary>
        private async Task<(string? Image, string? Error)> StoreImageAsync(string value)
        {
            if (imageStore == null || value.StartsWith("http", StringComparison.OrdinalIgnoreCase)) return (value, null);
            var comma = value.IndexOf(',');
            var raw = value.StartsWith("data:", StringComparison.OrdinalIgnoreCase) && comma > 0 ? value[(comma + 1)..] : value;
            byte[] bytes;
            try { bytes = Convert.FromBase64String(raw); }
            catch (FormatException) { return (null, "La imagen no tiene un formato válido."); }
            if (bytes.Length > BocciaCoaching.Services.ImageUpload.MaxBytes) return (null, "La imagen pesa más de 5 MB.");
            var type = BocciaCoaching.Services.ImageUpload.DetectType(bytes);
            if (type == null) return (null, "La foto debe ser PNG, JPG o WebP.");
            return (await imageStore.TryPutAsync(bytes, type, BocciaCoaching.Services.ImageStore.Avatars) ?? value, null);
        }

        /// <summary>
        /// Actualiza la URL/ubicación de la imagen de perfil del usuario
        /// </summary>
        public async Task<ResponseContract<string?>> UpdateUserImageAsync(Guid userId, string imageUrl)
        {
            try
            {
                var user = await context.Users.FirstOrDefaultAsync(u => u.UserId == userId);
                if (user == null)
                    return ResponseContract<string?>.Fail("Usuario no encontrado");

                var previous = user.Image;

                user.Image = imageUrl;
                user.UpdatedAt = DateTime.Now;

                context.Users.Update(user);
                await context.SaveChangesAsync();

                return ResponseContract<string?>.Ok(previous, "Imagen de usuario actualizada correctamente");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error en UpdateUserImageAsync: {ex.Message}");
                return ResponseContract<string?>.Fail("Error al actualizar la imagen del usuario. Intenta nuevamente.");
            }
        }

        /// <summary>
        /// Obtener usuario directamente por ID (para uso en servicios)
        /// </summary>
        public async Task<User?> GetUserEntityByIdAsync(Guid id)
        {
            try
            {
                return await context.Users.FirstOrDefaultAsync(u => u.UserId == id);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error en GetUserEntityByIdAsync: {ex.Message}");
                return null;
            }
        }
    }
}
