namespace Horus.ProcessApi;

// PAPI's public enums. XAPI keeps its own copy; the services share no assemblies.

public enum Channel { Sms, Email, Url }

public enum InvestigationStatus { Pending, Completed, Failed }

/// <summary>
/// Ordered by severity. Undetermined means "no signals found", never "safe": absence of
/// evidence is not evidence of legitimacy.
/// </summary>
public enum RiskLevel { Undetermined, Low, Medium, High }
