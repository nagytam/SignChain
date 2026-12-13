namespace SignChain;

/// <summary>Thrown when a SignChain value, file or operation is invalid.</summary>
public class SignChainException : Exception
{
    public SignChainException(string message) : base(message)
    {
    }

    public SignChainException(string message, Exception innerException) : base(message, innerException)
    {
    }
}
