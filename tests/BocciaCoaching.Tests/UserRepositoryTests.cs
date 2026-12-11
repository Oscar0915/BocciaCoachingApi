using BocciaCoaching.Data;
using BocciaCoaching.Models.DTO.User;
using BocciaCoaching.Models.Entities;
using BocciaCoaching.Repositories;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace BocciaCoaching.Tests
{
    public class UserRepositoryTests
    {
        [Fact]
        public async Task UpdatePassword_ConEmailSinUserId_ActualizaLaContrasena()
        {
            var options = new DbContextOptionsBuilder<ApplicationDbContext>()
                .UseInMemoryDatabase(Guid.NewGuid().ToString())
                .Options;
            await using var context = new ApplicationDbContext(options);
            var user = new User
            {
                UserId = Guid.NewGuid(),
                Email = "usuario@example.com",
                Password = BCrypt.Net.BCrypt.HashPassword("contraseña-anterior")
            };
            context.Users.Add(user);
            await context.SaveChangesAsync();
            var repository = new UserRepository(context);

            var result = await repository.UpdatePassword(new UpdatePasswordDto
            {
                Email = user.Email,
                NewPassword = "contraseña-nueva",
                ConfirmPassword = "contraseña-nueva"
            });

            result.Success.Should().BeTrue();
            BCrypt.Net.BCrypt.Verify("contraseña-nueva", user.Password).Should().BeTrue();
        }
    
        [Fact]
        public async Task Login_BloqueaLaCuentaTrasCincoFallos_AunqueLuegoUseLaContrasenaCorrecta()
        {
            var options = new DbContextOptionsBuilder<ApplicationDbContext>()
                .UseInMemoryDatabase(Guid.NewGuid().ToString())
                .Options;
            await using var context = new ApplicationDbContext(options);
            var user = new User
            {
                UserId = Guid.NewGuid(),
                Email = "atleta@example.com",
                Password = BCrypt.Net.BCrypt.HashPassword("clave-buena-1")
            };
            context.Users.Add(user);
            await context.SaveChangesAsync();
            var repository = new UserRepository(context);

            for (var i = 0; i < UserRepository.MaxFailedLogins; i++)
                (await repository.Login(new BocciaCoaching.Models.DTO.Auth.LoginRequestDto { Email = user.Email, Password = "mala" }))
                    .Success.Should().BeFalse();

            user.LockoutUntil.Should().NotBeNull();
            var locked = await repository.Login(new BocciaCoaching.Models.DTO.Auth.LoginRequestDto { Email = user.Email, Password = "clave-buena-1" });
            locked.Success.Should().BeFalse();
            locked.Message.Should().Be(UserRepository.AccountLockedMessage);
        }
}
}
