using Moq;
using Server.Models.DTO.Responses;


namespace Server.Tests.Tests.Unit;


[TestClass]
public class PlanningServiceScheduleTests
{
    private static readonly DateTime WindowStart = new(2027, 1, 1);
    private static readonly DateTime WindowEnd = new(2027, 2, 1);

    private readonly Mock<IPlanningRepository> _repository = new();

    private PlanningService CreateService() => new(
        _repository.Object,
        Mock.Of<ICalculateService>(),
        Mock.Of<IAgendaService>(),
        Mock.Of<IAuditService>());

    private void SetupBusyIntervals(params (DateTime Start, DateTime End)[] intervals) =>
        _repository
            .Setup(r => r.GetBusyIntervalsAsync(It.IsAny<int>(), It.IsAny<DateTime>(), It.IsAny<DateTime>()))
            .ReturnsAsync(intervals.ToList());

    [TestMethod]
    public async Task GetSpecialistScheduleAsync_ZonderIntervallen_GeeftLegeLijst()
    {
        SetupBusyIntervals();

        var result = await CreateService().GetSpecialistScheduleAsync(1, WindowStart, WindowEnd);

        Assert.AreEqual(0, result.Count);
    }

    [TestMethod]
    public async Task GetSpecialistScheduleAsync_SorteertOpBegintijd()
    {
        SetupBusyIntervals(
            (new DateTime(2027, 1, 12, 11, 0, 0), new DateTime(2027, 1, 12, 12, 0, 0)),
            (new DateTime(2027, 1, 12, 9, 0, 0), new DateTime(2027, 1, 12, 10, 0, 0)));

        var result = await CreateService().GetSpecialistScheduleAsync(1, WindowStart, WindowEnd);

        Assert.AreEqual(2, result.Count);
        Assert.AreEqual(9, result[0].StartTime.Hour);
        Assert.AreEqual(11, result[1].StartTime.Hour);
    }

    [TestMethod]
    public async Task GetSpecialistScheduleAsync_Wintertijd_GebruiktOffsetPlusEen()
    {
        SetupBusyIntervals((new DateTime(2027, 1, 12, 14, 0, 0), new DateTime(2027, 1, 12, 15, 0, 0)));

        var result = await CreateService().GetSpecialistScheduleAsync(1, WindowStart, WindowEnd);

        Assert.AreEqual(1, result.Count);
        Assert.AreEqual(TimeSpan.FromHours(1), result[0].StartTime.Offset);
        Assert.AreEqual(new DateTimeOffset(2027, 1, 12, 14, 0, 0, TimeSpan.FromHours(1)), result[0].StartTime);
        Assert.AreEqual(new DateTimeOffset(2027, 1, 12, 15, 0, 0, TimeSpan.FromHours(1)), result[0].EndTime);
    }

    [TestMethod]
    public async Task GetSpecialistScheduleAsync_Zomertijd_GebruiktOffsetPlusTwee()
    {
        SetupBusyIntervals((new DateTime(2027, 7, 14, 14, 0, 0), new DateTime(2027, 7, 14, 15, 0, 0)));

        var result = await CreateService().GetSpecialistScheduleAsync(1, new DateTime(2027, 7, 1), new DateTime(2027, 8, 1));

        Assert.AreEqual(1, result.Count);
        Assert.AreEqual(TimeSpan.FromHours(2), result[0].StartTime.Offset);
        Assert.AreEqual(new DateTimeOffset(2027, 7, 14, 14, 0, 0, TimeSpan.FromHours(2)), result[0].StartTime);
    }

    [TestMethod]
    public async Task GetSpecialistScheduleAsync_GeeftSpecialistEnVensterDoorAanRepository()
    {
        SetupBusyIntervals();

        await CreateService().GetSpecialistScheduleAsync(7, WindowStart, WindowEnd);

        _repository.Verify(r => r.GetBusyIntervalsAsync(7, WindowStart, WindowEnd), Times.Once);
    }

    [TestMethod]
    public void SpecialistScheduleResponseDTO_BevatAlleenBeginEnEinde()
    {
        var properties = typeof(SpecialistScheduleResponseDTO)
            .GetProperties()
            .Select(property => property.Name)
            .ToArray();

        CollectionAssert.AreEquivalent(
            new[]
            {
                nameof(SpecialistScheduleResponseDTO.StartTime),
                nameof(SpecialistScheduleResponseDTO.EndTime),
            },
            properties);
    }
}