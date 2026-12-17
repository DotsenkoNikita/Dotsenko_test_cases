using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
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
    public class CategoryControllerTests
    {
        private readonly Mock<ICategoryRepository> _categoryRepoMock;
        private readonly Mock<IUnitOfWork> _unitOfWorkMock;
        private readonly CategoryController _controller;

        public CategoryControllerTests()
        {
            _categoryRepoMock = new Mock<ICategoryRepository>();
            _unitOfWorkMock = new Mock<IUnitOfWork>();
            _unitOfWorkMock.Setup(uow => uow.Category).Returns(_categoryRepoMock.Object);
            _controller = new CategoryController(_unitOfWorkMock.Object);
        }

        // GetAll() returns the given collection
        private void SetupGetAll(IEnumerable<Category> categories)
        {
            _categoryRepoMock.Setup(r => r.GetAll(It.IsAny<string>()))
                .Returns(() => categories);
        }

        // GetT(predicate) really evaluates the predicate built by the controller against the given data,
        // so tests also check that the controller filters by the right id.
        private void SetupGetT(IEnumerable<Category> categories)
        {
            _categoryRepoMock
                .Setup(r => r.GetT(It.IsAny<Expression<Func<Category, bool>>>(), It.IsAny<string>()))
                .Returns((Expression<Func<Category, bool>> predicate, string? includeProperties) =>
                    categories.AsQueryable().FirstOrDefault(predicate)!);
        }

        // Get(): list of categories
        [Fact]
        public void GetCategories_All_ReturnAllCategories()
        {
            // Arrange
            Mock<ICategoryRepository> repositoryMock = new Mock<ICategoryRepository>();

            repositoryMock.Setup(r => r.GetAll(It.IsAny<string>()))
                .Returns(() => CategoryDataset.Categories);
            var mockUnitOfWork = new Mock<IUnitOfWork>();
            mockUnitOfWork.Setup(uow => uow.Category).Returns(repositoryMock.Object);
            var controller = new CategoryController(mockUnitOfWork.Object);

            // Act
            var result = controller.Get();

            // Assert
            Assert.Equal(CategoryDataset.Categories, result.Categories);
        }

        [Fact]
        public void GetCategories_EmptyRepository_ReturnsEmptyCollection()
        {
            // Arrange
            SetupGetAll(new List<Category>());

            // Act
            var result = _controller.Get();

            // Assert
            Assert.Empty(result.Categories);
        }

        [Fact]
        public void GetCategories_Always_QueriesRepositoryExactlyOnce()
        {
            // Arrange
            SetupGetAll(CategoryDataset.Categories);

            // Act
            _controller.Get();

            // Assert
            _categoryRepoMock.Verify(r => r.GetAll(null), Times.Once());
        }

        // Get(int id): one category
        [Theory]
        [InlineData(1, "Test1")]
        [InlineData(2, "Test2")]
        [InlineData(3, "Test3")]
        [InlineData(4, "Test4")]
        public void GetCategoryById_ExistingId_ReturnsMatchingCategory(int id, string expectedName)
        {
            // Arrange
            SetupGetT(CategoryDataset.Categories);

            // Act
            var result = _controller.Get(id);

            // Assert
            Assert.Equal(expectedName, result.Category.Name);
        }

        [Theory]
        [InlineData(0)]
        [InlineData(-1)]
        [InlineData(999)]
        [InlineData(int.MaxValue)]
        public void GetCategoryById_NonExistingId_ReturnsNullCategory(int id)
        {
            // Arrange
            SetupGetT(CategoryDataset.Categories);

            // Act
            var result = _controller.Get(id);

            // Assert
            Assert.Null(result.Category);
        }

        // CreateUpdate(CategoryVM): create or update
        [Fact]
        public void CreateUpdate_NewCategory_AddsCategoryAndSaves()
        {
            // Arrange
            var vm = new CategoryVM { Category = new Category { Id = 0, Name = "New category", DisplayOrder = 5 } };

            // Act
            _controller.CreateUpdate(vm);

            // Assert
            _categoryRepoMock.Verify(r => r.Add(vm.Category), Times.Once());
            _unitOfWorkMock.Verify(uow => uow.Save(), Times.Once());
        }

        [Fact]
        public void CreateUpdate_NewCategory_DoesNotCallUpdate()
        {
            // Arrange
            var vm = new CategoryVM { Category = new Category { Id = 0, Name = "New category" } };

            // Act
            _controller.CreateUpdate(vm);

            // Assert
            _categoryRepoMock.Verify(r => r.Update(It.IsAny<Category>()), Times.Never());
        }

        [Theory]
        [InlineData(1)]
        [InlineData(42)]
        [InlineData(int.MaxValue)]
        public void CreateUpdate_ExistingCategory_UpdatesCategoryAndSaves(int id)
        {
            // Arrange
            var vm = new CategoryVM { Category = new Category { Id = id, Name = "Changed name" } };

            // Act
            _controller.CreateUpdate(vm);

            // Assert
            _categoryRepoMock.Verify(r => r.Update(vm.Category), Times.Once());
            _unitOfWorkMock.Verify(uow => uow.Save(), Times.Once());
        }

        [Fact]
        public void CreateUpdate_ExistingCategory_DoesNotCallAdd()
        {
            // Arrange
            var vm = new CategoryVM { Category = new Category { Id = 3, Name = "Changed name" } };

            // Act
            _controller.CreateUpdate(vm);

            // Assert
            _categoryRepoMock.Verify(r => r.Add(It.IsAny<Category>()), Times.Never());
        }

        [Theory]
        [InlineData(0)]
        [InlineData(5)]
        public void CreateUpdate_InvalidModel_ThrowsExceptionAndChangesNothing(int id)
        {
            // Arrange
            var vm = new CategoryVM { Category = new Category { Id = id } };
            _controller.ModelState.AddModelError("Name", "The Name field is required.");

            // Act
            var exception = Assert.Throws<Exception>(() => _controller.CreateUpdate(vm));

            // Assert
            Assert.Equal("Model is invalid", exception.Message);
            _categoryRepoMock.Verify(r => r.Add(It.IsAny<Category>()), Times.Never());
            _categoryRepoMock.Verify(r => r.Update(It.IsAny<Category>()), Times.Never());
            _unitOfWorkMock.Verify(uow => uow.Save(), Times.Never());
        }

        // DeleteData(int? id): delete
        [Theory]
        [InlineData(1)]
        [InlineData(2)]
        [InlineData(3)]
        [InlineData(4)]
        public void DeleteData_ExistingCategory_DeletesCategoryAndSaves(int id)
        {
            // Arrange
            SetupGetT(CategoryDataset.Categories);
            var expectedCategory = CategoryDataset.Categories.Single(c => c.Id == id);

            // Act
            _controller.DeleteData(id);

            // Assert
            _categoryRepoMock.Verify(r => r.Delete(expectedCategory), Times.Once());
            _unitOfWorkMock.Verify(uow => uow.Save(), Times.Once());
        }

        [Theory]
        [InlineData(0)]
        [InlineData(-5)]
        [InlineData(999)]
        public void DeleteData_NonExistingCategory_ThrowsNotFoundAndChangesNothing(int id)
        {
            // Arrange
            SetupGetT(CategoryDataset.Categories);

            // Act
            var exception = Assert.Throws<Exception>(() => _controller.DeleteData(id));

            // Assert
            Assert.Equal("Category not found", exception.Message);
            _categoryRepoMock.Verify(r => r.Delete(It.IsAny<Category>()), Times.Never());
            _unitOfWorkMock.Verify(uow => uow.Save(), Times.Never());
        }

        [Fact]
        public void DeleteData_NullId_ThrowsNotFoundAndChangesNothing()
        {
            // Arrange
            SetupGetT(CategoryDataset.Categories);

            // Act
            var exception = Assert.Throws<Exception>(() => _controller.DeleteData(null));

            // Assert
            Assert.Equal("Category not found", exception.Message);
            _categoryRepoMock.Verify(r => r.Delete(It.IsAny<Category>()), Times.Never());
            _unitOfWorkMock.Verify(uow => uow.Save(), Times.Never());
        }


        // Access control, attributes on the controller
        [Fact]
        public void CategoryController_RequiresAdminRole()
        {
            // Act
            var attribute = typeof(CategoryController).GetCustomAttribute<AuthorizeAttribute>();

            // Assert
            Assert.NotNull(attribute);
            Assert.Equal(WebSiteRole.Role_Admin, attribute!.Roles);
        }

        [Fact]
        public void CategoryController_BelongsToAdminArea()
        {
            // Act
            var attribute = typeof(CategoryController).GetCustomAttribute<AreaAttribute>();

            // Assert
            Assert.NotNull(attribute);
            Assert.Equal("Admin", attribute!.RouteValue);
        }
    }
}