using System.Collections.Generic;
using System.Security.Claims;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Moq;
using VirtoCommerce.NotificationsModule.Core;
using VirtoCommerce.NotificationsModule.Core.Model;
using VirtoCommerce.NotificationsModule.Core.Model.Search;
using VirtoCommerce.NotificationsModule.Core.Services;
using VirtoCommerce.NotificationsModule.Web.Controllers;
using Xunit;

namespace VirtoCommerce.NotificationsModule.Tests.UnitTests
{
    public class NotificationLayoutsControllerUnitTests
    {
        private readonly Mock<INotificationLayoutService> _layoutServiceMock;
        private readonly Mock<INotificationLayoutSearchService> _layoutSearchServiceMock;
        private readonly Mock<IAuthorizationService> _authorizationServiceMock;
        private readonly NotificationLayoutsController _controller;

        public NotificationLayoutsControllerUnitTests()
        {
            _layoutServiceMock = new Mock<INotificationLayoutService>();
            _layoutSearchServiceMock = new Mock<INotificationLayoutSearchService>();
            _authorizationServiceMock = new Mock<IAuthorizationService>();
            _controller = new NotificationLayoutsController(
                _layoutServiceMock.Object,
                _layoutSearchServiceMock.Object,
                _authorizationServiceMock.Object)
            {
                ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext { User = new ClaimsPrincipal(new ClaimsIdentity()) } },
            };
            _layoutSearchServiceMock
                .Setup(x => x.SearchAsync(It.IsAny<NotificationLayoutSearchCriteria>(), It.IsAny<bool>()))
                .ReturnsAsync(new NotificationLayoutSearchResult { Results = [] });
        }

        // CreateNotificationLayout

        [Fact]
        public async Task CreateNotificationLayout_IdOfExistingLayout_SavedAsNewLayout()
        {
            var layout = new NotificationLayout { Id = "existing-uuid", Name = "New Layout", Template = "x" };

            var result = await _controller.CreateNotificationLayout(layout);

            Assert.IsType<OkObjectResult>(result.Result);
            _layoutServiceMock.Verify(x => x.SaveChangesAsync(
                It.Is<IList<NotificationLayout>>(list => list.Count == 1 && list[0].Id == null && list[0].Name == "New Layout")), Times.Once);
        }

        [Fact]
        public async Task CreateNotificationLayout_NameOfExistingOrPredefinedLayout_ReturnsConflict()
        {
            _layoutSearchServiceMock
                .Setup(x => x.SearchAsync(It.Is<NotificationLayoutSearchCriteria>(c => c.Names != null && c.Names.Contains("Default")), It.IsAny<bool>()))
                .ReturnsAsync(new NotificationLayoutSearchResult { Results = [new NotificationLayout { Id = "Default", Name = "Default", IsPredefined = true }] });

            var result = await _controller.CreateNotificationLayout(new NotificationLayout { Id = "Default", Name = "Default", Template = "x" });

            Assert.IsType<ConflictObjectResult>(result.Result);
            _layoutServiceMock.Verify(x => x.SaveChangesAsync(It.IsAny<IList<NotificationLayout>>()), Times.Never);
        }

        [Fact]
        public async Task CreateNotificationLayout_DefaultWithoutUpdatePermission_ReturnsForbid()
        {
            SetupUpdatePermission(false);

            var result = await _controller.CreateNotificationLayout(new NotificationLayout { Name = "New Layout", IsDefault = true });

            Assert.IsType<ForbidResult>(result.Result);
            _layoutServiceMock.Verify(x => x.SaveChangesAsync(It.IsAny<IList<NotificationLayout>>()), Times.Never);
        }

        [Fact]
        public async Task CreateNotificationLayout_DefaultWithUpdatePermission_ReplacesCurrentDefault()
        {
            SetupUpdatePermission(true);
            _layoutSearchServiceMock
                .Setup(x => x.SearchAsync(It.Is<NotificationLayoutSearchCriteria>(c => c.IsDefault == true), It.IsAny<bool>()))
                .ReturnsAsync(new NotificationLayoutSearchResult { Results = [new NotificationLayout { Id = "old-default", Name = "Old", IsDefault = true }] });

            await _controller.CreateNotificationLayout(new NotificationLayout { Name = "New Layout", IsDefault = true });

            _layoutServiceMock.Verify(x => x.SaveChangesAsync(
                It.Is<IList<NotificationLayout>>(list => list.Count == 2 && list[1].Id == "old-default" && !list[1].IsDefault)), Times.Once);
        }

        private void SetupUpdatePermission(bool granted)
        {
            _authorizationServiceMock
                .Setup(x => x.AuthorizeAsync(It.IsAny<ClaimsPrincipal>(), It.IsAny<object>(), ModuleConstants.Security.Permissions.Update))
                .ReturnsAsync(granted ? AuthorizationResult.Success() : AuthorizationResult.Failed());
        }

        // UpdateNotificationLayout

        [Fact]
        public async Task UpdateNotificationLayout_NonPredefinedLayout_IdUnchanged()
        {
            // Arrange — custom layout not registered in the registrar
            var layout = new NotificationLayout { Id = "some-uuid", Name = "Custom Layout" };
            _layoutSearchServiceMock
                .Setup(x => x.SearchAsync(It.IsAny<NotificationLayoutSearchCriteria>(), It.IsAny<bool>()))
                .ReturnsAsync(new NotificationLayoutSearchResult());

            // Act
            await _controller.UpdateNotificationLayout(layout);

            // Assert — Id must remain unchanged
            _layoutServiceMock.Verify(x => x.SaveChangesAsync(
                It.Is<IList<NotificationLayout>>(list => list[0].Id == "some-uuid")), Times.Once);
        }

        // ResetNotificationLayoutToDefault

        [Fact]
        public async Task ResetNotificationLayoutToDefault_PredefinedOverride_DeletesAndReturnsNoContent()
        {
            // Arrange — DB override of a predefined layout
            const string id = "real-uuid";
            const string name = "Default";
            _layoutServiceMock
                .Setup(x => x.GetAsync(It.Is<IList<string>>(ids => ids.Contains(id)), It.IsAny<string>(), It.IsAny<bool>()))
                .ReturnsAsync([new NotificationLayout { Id = id, Name = name, IsPredefined = true }]);

            // Act
            var result = await _controller.ResetNotificationLayoutToDefault(id);

            // Assert
            Assert.IsType<NoContentResult>(result);
            _layoutServiceMock.Verify(x => x.DeleteAsync(new[] { id }, It.IsAny<bool>()), Times.Once);
        }

        [Fact]
        public async Task ResetNotificationLayoutToDefault_PredefinedNoDbOverride_ReturnsNoContentWithoutDelete()
        {
            // Arrange — predefined layout with no DB override (id == name)
            const string name = "Default";
            _layoutServiceMock
                .Setup(x => x.GetAsync(It.Is<IList<string>>(ids => ids.Contains(name)), It.IsAny<string>(), It.IsAny<bool>()))
                .ReturnsAsync([new NotificationLayout { Id = name, Name = name, IsPredefined = true }]);

            // Act
            var result = await _controller.ResetNotificationLayoutToDefault(name);

            // Assert — nothing to delete, but still NoContent
            Assert.IsType<NoContentResult>(result);
            _layoutServiceMock.Verify(x => x.DeleteAsync(It.IsAny<IList<string>>(), It.IsAny<bool>()), Times.Never);
        }

        [Fact]
        public async Task ResetNotificationLayoutToDefault_NoDbRecord_ReturnsNotFound()
        {
            // Arrange
            _layoutServiceMock
                .Setup(x => x.GetAsync(It.IsAny<IList<string>>(), It.IsAny<string>(), It.IsAny<bool>()))
                .ReturnsAsync([]);

            // Act
            var result = await _controller.ResetNotificationLayoutToDefault("nonexistent-id");

            // Assert
            Assert.IsType<NotFoundResult>(result);
            _layoutServiceMock.Verify(x => x.DeleteAsync(It.IsAny<IList<string>>(), It.IsAny<bool>()), Times.Never);
        }

        [Fact]
        public async Task ResetNotificationLayoutToDefault_CustomLayout_ReturnsNotFound()
        {
            // Arrange — DB record exists but it's a user-created layout (not predefined)
            const string id = "custom-uuid";
            _layoutServiceMock
                .Setup(x => x.GetAsync(It.Is<IList<string>>(ids => ids.Contains(id)), It.IsAny<string>(), It.IsAny<bool>()))
                .ReturnsAsync([new NotificationLayout { Id = id, Name = "My Custom Layout", IsPredefined = false }]);

            // Act
            var result = await _controller.ResetNotificationLayoutToDefault(id);

            // Assert — custom layouts cannot be reset
            Assert.IsType<NotFoundResult>(result);
            _layoutServiceMock.Verify(x => x.DeleteAsync(It.IsAny<IList<string>>(), It.IsAny<bool>()), Times.Never);
        }
    }
}
