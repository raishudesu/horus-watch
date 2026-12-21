namespace Horus.BackendApi.Features.Investigations;

// XAPI's copy of PAPI's enums (serialized as strings on both sides).

public enum InvestigationChannel { Sms, Email, Url }

public enum InvestigationStatus { Pending, Completed, Failed }

/// <summary>Undetermined means "no signals found", never "safe".</summary>
public enum RiskLevel { Undetermined, Low, Medium, High }
