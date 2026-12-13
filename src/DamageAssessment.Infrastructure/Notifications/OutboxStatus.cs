namespace DamageAssessment.Infrastructure.Notifications;

/// <summary>Delivery state of a stored event (Plan decision 9). Phase 5 only writes <see cref="Pending"/>; Phase 7 moves it on.</summary>
internal enum OutboxStatus { Pending, Delivered, Failed, NotApplicable }
