using ShoppingCart.Models;
using ShoppingCart.Utility;

namespace ShoppingCart.Tests.Datasets
{

    public static class OrderDataset
    {
        public static List<OrderHeader> CreateOrderHeaders()
        {
            return new List<OrderHeader>
            {
                new OrderHeader
                {
                    Id = 1,
                    ApplicationUserId = "user-1",
                    Name = "Chelovek Chelovekov",
                    Phone = "+380000000000",
                    Address = "Central park",
                    City = "Kharkiv",
                    State = "Kharkivska",
                    PostalCode = "61100",
                    DateOfOrder = new DateTime(2024, 3, 1),
                    OrderTotal = 150,
                    OrderStatus = OrderStatus.StatusPending,
                    PaymentStatus = PaymentStatus.StatusPending
                },
                new OrderHeader
                {
                    Id = 2,
                    ApplicationUserId = "user-2",
                    Name = "Denis Dotsenko",
                    Phone = "+380681231232",
                    Address = "NURE, corp.2",
                    City = "Kharkiv",
                    State = "Kharkivska",
                    PostalCode = "61000",
                    DateOfOrder = new DateTime(2024, 3, 2),
                    OrderTotal = 50,
                    OrderStatus = OrderStatus.StatusApproved,
                    PaymentStatus = PaymentStatus.StatusApproved,
                    PaymentIntentId = "pi_test_123"
                },
                new OrderHeader
                {
                    Id = 3,
                    ApplicationUserId = "user-3",
                    Name = "Mykyta dotsenko",
                    Phone = "+380687777777",
                    Address = "NURE, corp. 1",
                    City = "Kharkiv",
                    State = "Kharkivska",
                    PostalCode = "61000",
                    DateOfOrder = new DateTime(2024, 3, 3),
                    OrderTotal = 0,
                    OrderStatus = OrderStatus.StatusPending,
                    PaymentStatus = PaymentStatus.StatusPending
                }
            };
        }

        public static List<OrderDetail> CreateOrderDetails()
        {
            return new List<OrderDetail>
            {
                new OrderDetail { Id = 1, OrderHeaderId = 1, ProductId = 10, Price = 50, Count = 2 },
                new OrderDetail { Id = 2, OrderHeaderId = 1, ProductId = 11, Price = 50, Count = 1 },
                new OrderDetail { Id = 3, OrderHeaderId = 2, ProductId = 10, Price = 50, Count = 1 }
            };
        }
    }
}