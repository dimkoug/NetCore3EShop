namespace ShopProject.Domain.Ordering;

public enum DeliveryMethod { Standard, Express }

/// <summary>How the customer will pay. The shop records the choice; it does not collect money itself.</summary>
public enum PaymentMethod { BankTransfer, CashOnDelivery }
