using Microsoft.AspNetCore.Authorization;
using Moq;
using ShoppingCart.DataAccess.Repositories;
using ShoppingCart.DataAccess.ViewModels;
using ShoppingCart.Models;
using ShoppingCart.Tests.Datasets;
using ShoppingCart.Utility;
using ShoppingCart.Web.Areas.Admin.Controllers;
using System.Linq.Expressions;
using System.Reflection;
using Xunit;

namespace ShoppingCart.Tests
{
    public class OrderControllerTests
    {
        private readonly Mock<IOrderHeaderRepository> _orderHeaderRepoMock;
        private readonly Mock<IOrderDetailRepository> _orderDetailRepoMock;
        private readonly Mock<IUnitOfWork> _unitOfWorkMock;
        private readonly OrderController _controller;

        private readonly List<OrderHeader> _headers = OrderDataset.CreateOrderHeaders();
        private readonly List<OrderDetail> _details = OrderDataset.CreateOrderDetails();

        public OrderControllerTests()
        {
            _orderHeaderRepoMock = new Mock<IOrderHeaderRepository>();
            _orderDetailRepoMock = new Mock<IOrderDetailRepository>();
            _unitOfWorkMock = new Mock<IUnitOfWork>();

            _unitOfWorkMock.Setup(uow => uow.OrderHeader).Returns(_orderHeaderRepoMock.Object);
            _unitOfWorkMock.Setup(uow => uow.OrderDetail).Returns(_orderDetailRepoMock.Object);

            _orderHeaderRepoMock
                .Setup(r => r.GetT(It.IsAny<Expression<Func<OrderHeader, bool>>>(), It.IsAny<string>()))
                .Returns((Expression<Func<OrderHeader, bool>> predicate, string? includeProperties) =>
                    _headers.AsQueryable().FirstOrDefault(predicate)!);

            _orderDetailRepoMock
                .Setup(r => r.GetAll(It.IsAny<string>()))
                .Returns(() => _details);

            _controller = new OrderController(_unitOfWorkMock.Object);
        }

        private static OrderVM CreateViewModel(int id, string? carrier = null, string? trackingNumber = null)
        {
            return new OrderVM
            {
                OrderHeader = new OrderHeader { Id = id, Carrier = carrier, TrackingNumber = trackingNumber }
            };
        }

        // OrderDetails(int id)
        [Theory]
        [InlineData(1)]
        [InlineData(2)]
        [InlineData(3)]
        public void OrderDetails_ExistingOrder_ReturnsMatchingHeader(int id)
        {
            // Arrange
            var expectedHeader = _headers.Single(h => h.Id == id);

            // Act
            var result = _controller.OrderDetails(id);

            // Assert
            Assert.Same(expectedHeader, result.OrderHeader);
        }

        [Fact]
        public void OrderDetails_OrderWithTwoItems_ReturnsOnlyItsOwnDetails()
        {
            // Act
            var result = _controller.OrderDetails(1);

            // Assert
            Assert.Equal(new[] { 1, 2 }, result.OrderDetails.Select(d => d.Id));
        }

        [Fact]
        public void OrderDetails_OrderWithoutItems_ReturnsEmptyDetails()
        {
            // Act
            var result = _controller.OrderDetails(3);

            // Assert
            Assert.Empty(result.OrderDetails);
        }

        [Fact]
        public void OrderDetails_NonExistingOrder_ReturnsNullHeaderAndNoDetails()
        {
            // Act
            var result = _controller.OrderDetails(999);

            // Assert
            Assert.Null(result.OrderHeader);
            Assert.Empty(result.OrderDetails);
        }

        [Fact]
        public void OrderDetails_Always_LoadsRelatedEntities()
        {
            // Act
            _controller.OrderDetails(1);

            // Assert
            _orderHeaderRepoMock.Verify(
                r => r.GetT(It.IsAny<Expression<Func<OrderHeader, bool>>>(), "ApplicationUser"), Times.Once());
            _orderDetailRepoMock.Verify(r => r.GetAll("Product"), Times.Once());
        }

        // SetToInProcess(OrderVM)
        [Theory]
        [InlineData(1)]
        [InlineData(2)]
        [InlineData(3)]
        public void SetToInProcess_AnyOrder_SetsInProcessStatusAndSaves(int id)
        {
            // Arrange
            var vm = CreateViewModel(id);

            // Act
            _controller.SetToInProcess(vm);

            // Assert
            _orderHeaderRepoMock.Verify(r => r.UpdateStatus(id, OrderStatus.StatusInProcess, null), Times.Once());
            _unitOfWorkMock.Verify(uow => uow.Save(), Times.Once());
        }

        // SetToShipped(OrderVM)
        [Fact]
        public void SetToShipped_ExistingOrder_CopiesCarrierAndTrackingNumber()
        {
            // Arrange
            var vm = CreateViewModel(1, "DHL", "TRK-777");
            var header = _headers.Single(h => h.Id == 1);

            // Act
            _controller.SetToShipped(vm);

            // Assert
            Assert.Equal("DHL", header.Carrier);
            Assert.Equal("TRK-777", header.TrackingNumber);
        }

        [Fact]
        public void SetToShipped_ExistingOrder_SetsShippedStatus()
        {
            // Arrange
            var vm = CreateViewModel(1, "DHL", "TRK-777");
            var header = _headers.Single(h => h.Id == 1);

            // Act
            _controller.SetToShipped(vm);

            // Assert
            Assert.Equal(OrderStatus.StatusShipped, header.OrderStatus);
        }

        [Fact]
        public void SetToShipped_ExistingOrder_SetsShippingDateToCurrentTime()
        {
            // Arrange
            var vm = CreateViewModel(1, "DHL", "TRK-777");
            var header = _headers.Single(h => h.Id == 1);
            var before = DateTime.Now;

            // Act
            _controller.SetToShipped(vm);
            var after = DateTime.Now;

            // Assert
            Assert.InRange(header.DateOfShipping, before, after);
        }

        [Fact]
        public void SetToShipped_ExistingOrder_UpdatesHeaderAndSaves()
        {
            // Arrange
            var vm = CreateViewModel(2, "UPS", "TRK-888");
            var header = _headers.Single(h => h.Id == 2);

            // Act
            _controller.SetToShipped(vm);

            // Assert
            _orderHeaderRepoMock.Verify(r => r.Update(header), Times.Once());
            _unitOfWorkMock.Verify(uow => uow.Save(), Times.Once());
        }

        [Fact]
        public void SetToShipped_NonExistingOrder_ThrowsAndSavesNothing()
        {
            var vm = CreateViewModel(999, "DHL", "TRK-777");

            // Act + Assert
            Assert.Throws<NullReferenceException>(() => _controller.SetToShipped(vm));
            _orderHeaderRepoMock.Verify(r => r.Update(It.IsAny<OrderHeader>()), Times.Never());
            _unitOfWorkMock.Verify(uow => uow.Save(), Times.Never());
        }

        // SetToCancelOrder(OrderVM)
        [Theory]
        [InlineData(null)]
        [InlineData(PaymentStatus.StatusPending)]
        [InlineData(PaymentStatus.StatusRejected)]
        [InlineData(PaymentStatus.StatusPaymentDelayed)]
        public void SetToCancelOrder_PaymentNotApproved_CancelsOrderWithoutRefund(string? paymentStatus)
        {
            // Arrange
            _headers.Single(h => h.Id == 1).PaymentStatus = paymentStatus;
            var vm = CreateViewModel(1);

            // Act
            _controller.SetToCancelOrder(vm);

            // Assert
            _orderHeaderRepoMock.Verify(r => r.UpdateStatus(1, OrderStatus.StatusCancelled, null), Times.Once());
            _unitOfWorkMock.Verify(uow => uow.Save(), Times.Once());
        }

        [Fact]
        public void SetToCancelOrder_ApprovedPaymentAndRefundFails_OrderIsNotCancelled()
        {
            var vm = CreateViewModel(2);

            // Act
            Assert.ThrowsAny<Exception>(() => _controller.SetToCancelOrder(vm));

            // Assert
            _orderHeaderRepoMock.Verify(
                r => r.UpdateStatus(It.IsAny<int>(), It.IsAny<string>(), It.IsAny<string>()), Times.Never());
            _unitOfWorkMock.Verify(uow => uow.Save(), Times.Never());
        }

        [Fact]
        public void SetToCancelOrder_NonExistingOrder_ThrowsAndSavesNothing()
        {
            // Arrange: no "order not found" check in the controller 
            var vm = CreateViewModel(999);

            // Act + Assert
            Assert.Throws<NullReferenceException>(() => _controller.SetToCancelOrder(vm));
            _unitOfWorkMock.Verify(uow => uow.Save(), Times.Never());
        }

        // Access control (attributes)
        [Fact]
        public void OrderController_RequiresAuthenticatedUserWithoutSpecificRole()
        {
            // Act
            var attribute = typeof(OrderController).GetCustomAttribute<AuthorizeAttribute>();

            // Assert
            Assert.NotNull(attribute);
            Assert.True(string.IsNullOrEmpty(attribute!.Roles));
        }

        [Theory]
        [InlineData(nameof(OrderController.SetToInProcess))]
        [InlineData(nameof(OrderController.SetToShipped))]
        [InlineData(nameof(OrderController.SetToCancelOrder))]
        public void StatusChangingActions_RequireAdminOrEmployeeRole(string methodName)
        {
            // Act
            var attribute = typeof(OrderController).GetMethod(methodName)!.GetCustomAttribute<AuthorizeAttribute>();

            // Assert
            Assert.NotNull(attribute);
            Assert.Equal($"{WebSiteRole.Role_Admin},{WebSiteRole.Role_Employee}", attribute!.Roles);
        }
    }
}