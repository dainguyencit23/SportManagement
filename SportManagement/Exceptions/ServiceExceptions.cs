namespace SportManagement.Exceptions;

public class ServiceNotFoundException : Exception
{
    public ServiceNotFoundException(string message) : base(message) { }
}

public class ServiceValidationException : Exception
{
    public ServiceValidationException(string message) : base(message) { }
}

public class ServiceConflictException : Exception
{
    public ServiceConflictException(string message) : base(message) { }
}

public class ServiceForbiddenException : Exception
{
    public ServiceForbiddenException(string message) : base(message) { }
}

public class ServiceInvalidStateException : Exception
{
    public ServiceInvalidStateException(string message) : base(message) { }
}

public class ServiceNotSupportedException : Exception
{
    public ServiceNotSupportedException(string message) : base(message) { }
}
