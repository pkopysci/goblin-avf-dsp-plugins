namespace QscDsps.Exceptions;

/// <summary>
/// Thrown when an inbound protocol frame (QRC null-terminated JSON, or an ECP line) grows past
/// the framer's configured maximum without finding its terminator, indicating a corrupt stream
/// that must be dropped and reconnected.
/// </summary>
internal sealed class FrameTooLargeException : Exception
{
    /// <summary>Initializes a new instance of the <see cref="FrameTooLargeException"/> class.</summary>
    public FrameTooLargeException()
    {
    }

    /// <summary>Initializes a new instance of the <see cref="FrameTooLargeException"/> class with a message.</summary>
    /// <param name="message">A message describing the oversized frame.</param>
    public FrameTooLargeException(string message) : base(message)
    {
    }

    /// <summary>Initializes a new instance of the <see cref="FrameTooLargeException"/> class with a message and inner exception.</summary>
    /// <param name="message">A message describing the oversized frame.</param>
    /// <param name="innerException">The exception that caused this one.</param>
    public FrameTooLargeException(string message, Exception innerException) : base(message, innerException)
    {
    }
}
