using BocciaCoaching.Models.DTO.AssessSaremas;
using BocciaCoaching.Services.SaremasDesign;
using Xunit;

namespace BocciaCoaching.Tests
{
    public class SaremasPlanLimitTests
    {
        private static SaremasPlanDto Plan(int components, int each) => new()
        {
            Items = Enumerable.Range(0, components * each).Select(i => new SaremasPlanItemDto
            {
                Number = i + 1,
                Component = $"Componente {i / each + 1}",
                Diagonal = "Roja",
            }).ToList(),
        };

        [Fact]
        public void LosCatorceComponentesConSeisLanzamientosCaben()
        {
            var (plan, error) = SaremasPlans.Normalize(Plan(14, 6));
            Assert.Null(error);
            Assert.Equal(84, plan!.Items.Count);
            Assert.Equal(84, SaremasPlans.Count(SaremasPlans.Serialize(plan)));
        }

        [Fact]
        public void MasDelMaximoSeRechaza()
        {
            Assert.Null(SaremasPlans.Normalize(Plan(SaremasPlans.MaxItems, 1)).Error);
            Assert.NotNull(SaremasPlans.Normalize(Plan(SaremasPlans.MaxItems + 1, 1)).Error);
        }
    }
}
