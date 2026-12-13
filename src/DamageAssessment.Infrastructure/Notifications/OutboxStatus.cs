namespace DamageAssessment.Infrastructure.Notifications;

/// <summary>Delivery state of a stored event (Plan decision 9). Intake writes <see cref="Pending"/>; the dispatcher moves it on.</summary>
internal enum OutboxStatus { Pending, Delivered, Failed, NotApplicable }
