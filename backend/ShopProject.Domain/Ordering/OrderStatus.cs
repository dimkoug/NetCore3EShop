namespace ShopProject.Domain.Ordering;

/// <summary>Where an order is. Cancelled and returned orders are kept, but what they did was undone.</summary>
public enum OrderStatus { Received, Sent, Delivered, ReturnRequested, Returned, Cancelled }

/// <summary>What the owner can do with an order. Which of them are possible depends on its status.</summary>
public enum OrderStep { Send, Deliver, Cancel, AcceptReturn, RefuseReturn }
