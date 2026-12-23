﻿﻿using BocciaCoaching.Models.DTO.Auth;
using BocciaCoaching.Models.DTO.General;
using BocciaCoaching.Models.DTO.User;
using BocciaCoaching.Models.DTO.User.Atlhete;

namespace BocciaCoaching.Services.Interfaces
{
    public interface IUserService
    {
        Task<ResponseContract<IEnumerable<InfoBasicUserDto>>> GetAllAsync();
        Task<ResponseContract<InfoBasicUserDto>> GetByIdAsync(Guid id);
        Task<ResponseContract<bool>> AddUser(InfoUserRegisterDto userDto);
        Task<ResponseContract<LoginResponseDto>> Login(LoginRequestDto loginDto);
        Task<ResponseContract<LoginResponseDto>> LoginWithGoogle(FirebaseLoginRequestDto loginDto);
        Task<ResponseContract<GoogleEmailVerificationDto>> VerifyGoogleEmail(FirebaseLoginRequestDto request);
        Task<ResponseContract<bool>> RegisterWithGoogle(GoogleRegisterRequestDto request);
        Task<ResponseContract<Guid>> RegistrarAtleta(AtlheteInfoSave atlheteInfoSave);
      
        Task<ResponseContract<ValidateEmailDto>> ValidateEmail(ValidateEmailDto email);

        /// <summary>
        /// Método para buscar atletas por nombre pertenecientes a un club o equipo
        /// </summary>
        /// <param name="user"></param>
        /// <returns></returns>
        Task<ResponseContract<List<AtlheteInfo>>> GetAthleteForName(SearchDataAthleteDto user);

        /// <summary>
        /// Actualizar la contraseña de un usuario
        /// </summary>
        /// <param name="updatePasswordDto"></param>
        /// <returns></returns>
        Task<ResponseContract<bool>> UpdatePassword(UpdatePasswordDto updatePasswordDto);

        /// <summary>
        /// Crea o cambia la contraseña del usuario confirmando su identidad con Google (en lugar de la
        /// contraseña actual). El correo de la cuenta de Google debe ser el del usuario.
        /// </summary>
        Task<ResponseContract<bool>> SetPasswordWithGoogleAsync(Guid userId, string idToken, string newPassword);

        /// <summary>
        /// Restablecer la contraseña de un usuario a partir de su email (recuperación de contraseña)
        /// </summary>
        /// <param name="resetPasswordDto"></param>
        /// <returns></returns>
        Task<ResponseContract<bool>> ResetPassword(ResetPasswordDto resetPasswordDto);

        /// <summary>
        /// Actualizar la información de un usuario
        /// </summary>
        /// <param name="updateUserInfoDto"></param>
        /// <returns></returns>
        Task<ResponseContract<bool>> UpdateUserInfo(UpdateUserInfoDto updateUserInfoDto);

        /// <summary>
        /// Actualiza la URL/ubicación de la imagen de perfil del usuario y devuelve la ruta anterior si existía
        /// </summary>
        Task<ResponseContract<string?>> UpdateUserImageAsync(Guid userId, string imageUrl);

    }
}
