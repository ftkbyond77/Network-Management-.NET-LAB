namespace NetworkManagement.Domain.Exceptions;

/// <summary>The requested item does not exist.</summary>
public class NotFoundException(string message) : Exception(message);

/// <summary>The request is valid but does not fit the current state.</summary>
public class ConflictException(string message) : Exception(message);
