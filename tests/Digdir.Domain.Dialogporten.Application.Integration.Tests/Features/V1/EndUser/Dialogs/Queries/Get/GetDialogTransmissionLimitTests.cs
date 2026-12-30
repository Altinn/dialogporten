using AwesomeAssertions;
using Digdir.Domain.Dialogporten.Application.Features.V1.EndUser.Dialogs.Queries.Get;
using Digdir.Domain.Dialogporten.Application.Integration.Tests.Common;
using Digdir.Domain.Dialogporten.Application.Integration.Tests.Common.ApplicationFlow;
using static Digdir.Domain.Dialogporten.Application.Integration.Tests.Features.V1.ServiceOwner.Dialogs.Queries.Get.GetDialogTransmissionLimitTests;

namespace Digdir.Domain.Dialogporten.Application.Integration.Tests.Features.V1.EndUser.Dialogs.Queries.Get;

[Collection(nameof(DialogCqrsCollectionFixture))]
public class GetDialogTransmissionLimitTests(DialogApplication application) : ApplicationCollectionFixture(application)
{
    private const int MaxTransmissions = 3;

    [Fact]
    public Task Get_Should_Return_Latest_Transmissions_Oldest_First_When_Over_Limit()
    {
        SetMaxTransmissions(MaxTransmissions);
        var transmissions = CreateTransmissionTimes(count: 5);

        return FlowBuilder.For(Application)
            .CreateSimpleDialog((x, _) => AddTransmissions(x, transmissions))
            .GetEndUserDialog()
            .ExecuteAndAssert<DialogDto>(x =>
            {
                x.HasMoreTransmissions.Should().BeTrue();
                x.Transmissions.Select(t => t.Id).Should().Equal(
                    transmissions.OrderBy(t => t.CreatedAt).TakeLast(MaxTransmissions).Select(t => t.Id));
            });
    }

    [Fact]
    public Task Get_Should_Return_All_Transmissions_When_At_Limit()
    {
        SetMaxTransmissions(MaxTransmissions);
        var transmissions = CreateTransmissionTimes(count: MaxTransmissions);

        return FlowBuilder.For(Application)
            .CreateSimpleDialog((x, _) => AddTransmissions(x, transmissions))
            .GetEndUserDialog()
            .ExecuteAndAssert<DialogDto>(x =>
            {
                x.HasMoreTransmissions.Should().BeFalse();
                x.Transmissions.Select(t => t.Id).Should().Equal(
                    transmissions.OrderBy(t => t.CreatedAt).Select(t => t.Id));
            });
    }

    [Fact]
    public Task Get_Should_Not_Report_More_Transmissions_For_Dialog_Without_Transmissions() =>
        FlowBuilder.For(Application)
            .CreateSimpleDialog()
            .GetEndUserDialog()
            .ExecuteAndAssert<DialogDto>(x =>
            {
                x.HasMoreTransmissions.Should().BeFalse();
                x.Transmissions.Should().BeEmpty();
            });
}
