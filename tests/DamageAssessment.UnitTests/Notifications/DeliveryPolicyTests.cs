using DamageAssessment.Application.Notifications;

namespace DamageAssessment.UnitTests.Notifications;

[TestFixture]
public class DeliveryPolicyTests
{
    [TestCase(1, 5)]
    [TestCase(2, 30)]
    [TestCase(3, 120)]
    [TestCase(4, 600)]
    [Property("Rule", "BL-93"), Property("Rule", "BL-98")]
    public void DelayAfterFailure_GrowsAlongTheDefaultSchedule(int failedAttempts, int expectedSeconds)
    {
        var policy = new DeliveryPolicy();

        Assert.That(policy.DelayAfterFailure(failedAttempts), Is.EqualTo(TimeSpan.FromSeconds(expectedSeconds)));
    }

    [Test, Property("Rule", "BL-93")]
    public void DelayAfterFailure_AtTheFifthFailure_ReturnsNull_SoTheEventIsMarkedFailed()
    {
        Assert.That(new DeliveryPolicy().DelayAfterFailure(5), Is.Null);
        Assert.That(new DeliveryPolicy().DelayAfterFailure(6), Is.Null);
    }

    [Test, Property("Rule", "BL-98")]
    public void DelayAfterFailure_WithShorterScheduleThanAttempts_RepeatsTheLastDelay()
    {
        var policy = new DeliveryPolicy { MaxFailedAttempts = 4, Backoff = new[] { TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(2) } };

        Assert.That(policy.DelayAfterFailure(3), Is.EqualTo(TimeSpan.FromSeconds(2)));
        Assert.That(policy.DelayAfterFailure(4), Is.Null);
    }

    [Test, Property("Rule", "BL-100"), Property("Rule", "BL-101")]
    public void Defaults_MatchTheApprovedValues()
    {
        var policy = new DeliveryPolicy();

        Assert.That(policy.LeaseDuration, Is.EqualTo(TimeSpan.FromSeconds(30)));
        Assert.That(policy.AttemptTimeout, Is.EqualTo(TimeSpan.FromSeconds(5)));
        Assert.That(policy.LeaseDuration, Is.GreaterThan(policy.AttemptTimeout));
        Assert.That(policy.PerCorporationConcurrency, Is.EqualTo(2));
        Assert.That(policy.GlobalConcurrency, Is.EqualTo(16));
    }

    [Test, Property("Rule", "BL-98")]
    public void Backoff_CannotBeChangedAfterwards_AndCopiesWhatItWasGiven()
    {
        var given = new[] { TimeSpan.FromSeconds(1) };
        var policy = new DeliveryPolicy { Backoff = given };
        given[0] = TimeSpan.FromHours(1);

        Assert.That(policy.Backoff[0], Is.EqualTo(TimeSpan.FromSeconds(1)));
        Assert.That(policy.Backoff, Is.Not.InstanceOf<TimeSpan[]>());
        Assert.Throws<NotSupportedException>(() => ((IList<TimeSpan>)policy.Backoff)[0] = TimeSpan.Zero);
    }

    [Test, Property("Rule", "BL-98")]
    public void InvalidSettings_AreRejectedWhenSet()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => _ = new DeliveryPolicy { Backoff = new[] { TimeSpan.Zero } });
        Assert.Throws<ArgumentOutOfRangeException>(() => _ = new DeliveryPolicy { MaxFailedAttempts = 0 });
        Assert.Throws<ArgumentOutOfRangeException>(() => _ = new DeliveryPolicy { PollInterval = TimeSpan.Zero });
        Assert.Throws<ArgumentOutOfRangeException>(() => _ = new DeliveryPolicy { PerCorporationConcurrency = 0 });
        Assert.Throws<ArgumentOutOfRangeException>(() => _ = new DeliveryPolicy { GlobalConcurrency = -1 });
    }

    [Test, Property("Rule", "BL-100")]
    public void Validate_AcceptsTheDefaults_AndALeaseExactlyOneMarginAboveTheTimeout()
    {
        Assert.DoesNotThrow(() => new DeliveryPolicy().Validate());
        var exact = new DeliveryPolicy { AttemptTimeout = TimeSpan.FromSeconds(10), LeaseDuration = TimeSpan.FromSeconds(10) + DeliveryPolicy.LeaseSafetyMargin };

        Assert.DoesNotThrow(() => exact.Validate());
    }

    [Test, Property("Rule", "BL-100")]
    public void Validate_AcceptsALongerLeaseAndALongerTimeoutTogether() =>
        Assert.DoesNotThrow(() => new DeliveryPolicy { AttemptTimeout = TimeSpan.FromSeconds(20), LeaseDuration = TimeSpan.FromMinutes(2) }.Validate());

    [Test, Property("Rule", "BL-100")]
    public void Validate_RejectsALeaseOneTickShortOfTheTimeoutPlusTheMargin()
    {
        var policy = new DeliveryPolicy
        {
            AttemptTimeout = TimeSpan.FromSeconds(10),
            LeaseDuration = TimeSpan.FromSeconds(10) + DeliveryPolicy.LeaseSafetyMargin - TimeSpan.FromTicks(1),
        };

        var error = Assert.Throws<InvalidOperationException>(policy.Validate);
        Assert.That(error!.Message, Does.Contain("LeaseDuration").And.Contain("AttemptTimeout"));
    }

    [TestCase(5, 5)]
    [TestCase(10, 5)]
    [TestCase(30, 30)]
    [TestCase(30, 28)]
    [Property("Rule", "BL-100")]
    public void Validate_RejectsALeaseThatIsNotLongerThanTheTimeoutPlusTheMargin(int timeoutSeconds, int leaseSeconds)
    {
        var policy = new DeliveryPolicy { AttemptTimeout = TimeSpan.FromSeconds(timeoutSeconds), LeaseDuration = TimeSpan.FromSeconds(leaseSeconds) };

        Assert.Throws<InvalidOperationException>(policy.Validate);
    }

    [Test, Property("Rule", "BL-100")]
    public void Validate_RejectsALongTimeoutWithTheDefaultLease() =>
        Assert.Throws<InvalidOperationException>(new DeliveryPolicy { AttemptTimeout = TimeSpan.FromSeconds(26) }.Validate);
}
