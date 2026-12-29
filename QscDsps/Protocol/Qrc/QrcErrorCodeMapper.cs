using QscDsps.Logging;

namespace QscDsps.Protocol.Qrc;

/// <summary>Maps raw numeric JSON-RPC error codes to the typed <see cref="QrcErrorCode"/> enumeration.</summary>
internal static class QrcErrorCodeMapper
{
    /// <summary>
    /// Resolves a raw error code to its typed equivalent. Unrecognized codes are logged as a warning
    /// and classified as <see cref="QrcErrorCode.ServerError"/>.
    /// </summary>
    /// <param name="code">The raw numeric error code from a JSON-RPC error response.</param>
    /// <param name="log">The log sink used to report unrecognized codes.</param>
    /// <returns>The typed error code.</returns>
    public static QrcErrorCode Resolve(int code, PluginLog log)
    {
        if (Enum.IsDefined(typeof(QrcErrorCode), code))
        {
            return (QrcErrorCode)code;
        }

        log.Warn($"unrecognized QRC error code {code}; classifying as ServerError");
        return QrcErrorCode.ServerError;
    }
}
