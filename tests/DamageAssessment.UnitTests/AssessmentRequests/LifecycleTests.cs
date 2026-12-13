using DamageAssessment.Domain.AssessmentRequests;
using static DamageAssessment.UnitTests.AssessmentRequests.AssessmentRequestTestData;

namespace DamageAssessment.UnitTests.AssessmentRequests;

[TestFixture]
public class LifecycleTests
{
    private static IEnumerable<TestCaseData> AllowedTransitions()
    {
        yield return new TestCaseData(AssessmentStatus.Open, TransitionAction.Start, AssessmentStatus.InReview, AuditTrigger.Started);
        yield return new TestCaseData(AssessmentStatus.InReview, TransitionAction.Complete, AssessmentStatus.Completed, AuditTrigger.Completed);
        yield return new TestCaseData(AssessmentStatus.AwaitingDocuments, TransitionAction.Cancel, AssessmentStatus.Cancelled, AuditTrigger.Cancelled);
        yield return new TestCaseData(AssessmentStatus.Open, TransitionAction.Cancel, AssessmentStatus.Cancelled, AuditTrigger.Cancelled);
        yield return new TestCaseData(AssessmentStatus.InReview, TransitionAction.Cancel, AssessmentStatus.Cancelled, AuditTrigger.Cancelled);
    }

    // Every (status, action) pair that is not in the table of BL-51: 15 pairs minus the 5 allowed ones.
    private static IEnumerable<TestCaseData> ForbiddenTransitions() =>
        from status in Enum.GetValues<AssessmentStatus>()
        from action in Enum.GetValues<TransitionAction>()
        where !AllowedTransitions().Any(a => (AssessmentStatus)a.Arguments[0]! == status && (TransitionAction)a.Arguments[1]! == action)
        select new TestCaseData(status, action);

    [TestCaseSource(nameof(AllowedTransitions))]
    [Property("Rule", "BL-51"), Property("Rule", "BL-75"), Property("Rule", "BL-77")]
    public void AllowedTransition_ChangesStatus_AndAppendsAHistoryEntry(
        AssessmentStatus from, TransitionAction action, AssessmentStatus to, AuditTrigger trigger)
    {
        var request = InStatus(from);
        var routeBefore = request.Route;
        var versionBefore = request.Version;
        var at = Now.AddHours(1);

        var result = request.Apply(action, at);

        Assert.That(result, Is.EqualTo(ChangeResult.Applied));
        Assert.That(request.Status, Is.EqualTo(to));
        Assert.That(request.Route, Is.EqualTo(routeBefore), "transitions never change the route");
        Assert.That(request.Version, Is.EqualTo(versionBefore + 1));
        Assert.That(request.UpdatedAtUtc, Is.EqualTo(at));
        var entry = request.History[^1];
        Assert.That(entry.Trigger, Is.EqualTo(trigger));
        Assert.That(entry.StatusBefore, Is.EqualTo(from));
        Assert.That(entry.StatusAfter, Is.EqualTo(to));
        Assert.That(entry.Version, Is.EqualTo(request.Version));
        Assert.That(entry.StatusChanged, Is.True);
    }

    [TestCaseSource(nameof(ForbiddenTransitions))]
    [Property("Rule", "BL-51"), Property("Rule", "BL-52"), Property("Rule", "BL-66")]
    public void ForbiddenTransition_IsRejected_AndLeavesTheRequestUntouched(AssessmentStatus from, TransitionAction action)
    {
        var request = InStatus(from);
        var version = request.Version;
        var updatedAt = request.UpdatedAtUtc;
        var historyCount = request.History.Count;

        var result = request.Apply(action, Now.AddHours(1));

        Assert.That(result, Is.EqualTo(ChangeResult.NotAllowedInStatus));
        Assert.That(request.Status, Is.EqualTo(from));
        Assert.That(request.Version, Is.EqualTo(version));
        Assert.That(request.UpdatedAtUtc, Is.EqualTo(updatedAt));
        Assert.That(request.History, Has.Count.EqualTo(historyCount));
    }

    [Test, Property("Rule", "BL-51")]
    public void ForbiddenTransitions_AreExactlyTenOfFifteen()
    {
        Assert.That(ForbiddenTransitions().Count(), Is.EqualTo(10));
    }

    [Test, Property("Rule", "BL-72"), Property("Rule", "BL-79")]
    public void Version_IncreasesByOnePerChange_AndHistoryFollowsIt()
    {
        var request = Open();

        request.Apply(TransitionAction.Start, Now.AddMinutes(1));
        request.Apply(TransitionAction.Complete, Now.AddMinutes(2));

        Assert.That(request.Version, Is.EqualTo(3));
        Assert.That(request.History.Select(e => e.Version), Is.EqualTo(new[] { 1, 2, 3 }));
    }

    [Test, Property("Rule", "BL-79")]
    public void HistoryOrder_IsByVersion_EvenWhenTimestampsAreEqual()
    {
        var request = Open();
        var sameInstant = Now.AddMinutes(1);

        request.Apply(TransitionAction.Start, sameInstant);
        request.Apply(TransitionAction.Complete, sameInstant);

        Assert.That(request.History.Select(e => e.Version), Is.Ordered.Ascending);
        Assert.That(request.History.Select(e => e.Trigger), Is.EqualTo(new[] { AuditTrigger.Created, AuditTrigger.Started, AuditTrigger.Completed }));
    }
}
