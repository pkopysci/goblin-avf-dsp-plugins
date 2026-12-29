namespace QscDsps.Protocol.Ecp;

/// <summary>Parsed payload of an ECP <c>sr</c> (status response) line.</summary>
/// <param name="DesignName">The active design's name.</param>
/// <param name="DesignId">The active design's opaque identifier.</param>
/// <param name="IsPrimary">true if this Core is configured as the primary of a redundant pair.</param>
/// <param name="IsActive">true if this Core is currently the active engine.</param>
internal sealed record EcpStatusResponse(string DesignName, string DesignId, bool IsPrimary, bool IsActive);
