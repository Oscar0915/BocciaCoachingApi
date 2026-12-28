using BocciaCoaching.Data;
using BocciaCoaching.Services.SaremasDesign;
using Microsoft.EntityFrameworkCore;
using Xunit;
namespace BocciaCoaching.Tests
{
    public class ZzMySqlRealTests
    {
        [Fact]
        public async Task MySqlReal()
        {
            var cs = "Server=127.0.0.1;Port=3306;Database=boccia;User=root;Password=prueba;";
            var o = new DbContextOptionsBuilder<ApplicationDbContext>().UseMySql(cs, ServerVersion.AutoDetect(cs)).Options;
            await using var db = new ApplicationDbContext(o);
            await db.Database.EnsureCreatedAsync();
            var coach = Guid.NewGuid();
            var svc = new SaremasTemplateService(db);
            var dto = SaremasPlans.StandardTemplate(); dto.Name = "Prueba ñ";
            var r = await svc.SaveAsync(coach, null, dto);
            Assert.Equal("Prueba ñ", r.Data!.Name);
            db.ChangeTracker.Clear();
            var list = await svc.ListAsync(coach);
            Assert.Contains(list.Data!, t => t.Name == "Prueba ñ" && t.Plan.Items.Count == 28);
            Assert.True((await svc.DeleteAsync(coach, r.Data.TemplateId!.Value)).Data);
        }
    }
}
