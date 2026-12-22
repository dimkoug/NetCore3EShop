namespace ShopProject.Domain.Common;

/// <summary>A business rule was violated. The message is safe to show to the user.</summary>
public class DomainException(string message, Exception? innerException = null) : Exception(message, innerException);
