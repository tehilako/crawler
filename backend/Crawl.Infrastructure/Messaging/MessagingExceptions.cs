namespace Crawl.Infrastructure.Messaging;

public class PoisonMessageException : Exception
{
    public PoisonMessageException(string message) : base(message)
    {
    }

    public PoisonMessageException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}

public class TransientMessageException : Exception
{
    public TransientMessageException(string message) : base(message)
    {
    }

    public TransientMessageException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
