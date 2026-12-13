using DamageAssessment.Domain.Corporations;

namespace DamageAssessment.Application.Corporations;

/// <summary>A country as configured for one corporation: its currency and the resolved routing configuration (BL-10..BL-13).</summary>
public sealed record CountryRouting(string CountryCode, string Currency, RoutingConfiguration Routing);
