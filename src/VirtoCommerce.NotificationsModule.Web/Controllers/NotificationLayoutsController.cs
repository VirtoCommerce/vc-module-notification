using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using VirtoCommerce.NotificationsModule.Core;
using VirtoCommerce.NotificationsModule.Core.Model;
using VirtoCommerce.NotificationsModule.Core.Model.Search;
using VirtoCommerce.NotificationsModule.Core.Services;
using VirtoCommerce.Platform.Core.Common;

namespace VirtoCommerce.NotificationsModule.Web.Controllers
{
    [Route("api/notification-layouts")]
    [Authorize]
    public class NotificationLayoutsController : Controller
    {
        private readonly INotificationLayoutService _layoutService;
        private readonly INotificationLayoutSearchService _layoutSearchService;
        private readonly IAuthorizationService _authorizationService;

        public NotificationLayoutsController(
            INotificationLayoutService layoutService,
            INotificationLayoutSearchService layoutSearchService,
            IAuthorizationService authorizationService)
        {
            _layoutService = layoutService;
            _layoutSearchService = layoutSearchService;
            _authorizationService = authorizationService;
        }

        [HttpGet]
        [Route("{id}")]
        [Authorize(ModuleConstants.Security.Permissions.Access)]
        public async Task<ActionResult<NotificationLayout>> GetNotificationLayoutById(string id)
        {
            var layout = await _layoutService.GetByIdAsync(id);
            return Ok(layout);
        }

        [HttpPost]
        [Route("search")]
        [Authorize(ModuleConstants.Security.Permissions.Read)]
        public async Task<ActionResult<NotificationLayoutSearchResult>> SearchNotificationLayouts([FromBody] NotificationLayoutSearchCriteria searchCriteria)
        {
            var searchResult = await _layoutSearchService.SearchAsync(searchCriteria);
            return Ok(searchResult);
        }

        [HttpPost]
        [Route("")]
        [Authorize(ModuleConstants.Security.Permissions.Create)]
        public async Task<ActionResult<NotificationLayout>> CreateNotificationLayout([FromBody] NotificationLayout layout)
        {
            // Create only adds a new layout: existing and predefined layouts are changed through update.
            layout.Id = null;

            if (!string.IsNullOrEmpty(layout.Name))
            {
                var sameNameLayouts = await _layoutSearchService.SearchAsync(new NotificationLayoutSearchCriteria { Names = [layout.Name], Take = 1 });
                if (sameNameLayouts.Results.Count > 0)
                {
                    return Conflict($"A notification layout named '{layout.Name}' already exists.");
                }
            }

            var layouts = new List<NotificationLayout> { layout };

            if (layout.IsDefault)
            {
                // The default layout wraps every e-mail and replaces the current default: that is an update.
                var authorizationResult = await _authorizationService.AuthorizeAsync(User, null, ModuleConstants.Security.Permissions.Update);
                if (!authorizationResult.Succeeded)
                {
                    return Forbid();
                }

                await AddCurrentDefaultLayoutAsync(layouts);
            }

            await _layoutService.SaveChangesAsync(layouts);
            return Ok(layout);
        }

        [HttpPut]
        [Route("")]
        [Authorize(ModuleConstants.Security.Permissions.Update)]
        [ProducesResponseType(typeof(NotificationLayout), StatusCodes.Status200OK)]
        public async Task<ActionResult<NotificationLayout>> UpdateNotificationLayout([FromBody] NotificationLayout layout)
        {
            var layouts = new List<NotificationLayout> { layout };

            if (layout.IsDefault)
            {
                await AddCurrentDefaultLayoutAsync(layouts);
            }

            await _layoutService.SaveChangesAsync(layouts);
            return Ok(layout);
        }

        [HttpDelete]
        [Route("")]
        [Authorize(ModuleConstants.Security.Permissions.Delete)]
        [ProducesResponseType(typeof(void), StatusCodes.Status204NoContent)]
        public async Task<ActionResult> DeleteNotificationLayout([FromQuery] string[] ids)
        {
            await _layoutService.DeleteAsync(ids);
            return NoContent();
        }

        /// <summary>
        /// Resets a customized layout back to its predefined (in-code) version
        /// by deleting the DB override. The predefined layout is served automatically afterward.
        /// </summary>
        [HttpPost]
        [Route("{id}/reset")]
        [Authorize(ModuleConstants.Security.Permissions.Update)]
        [ProducesResponseType(typeof(void), StatusCodes.Status204NoContent)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<ActionResult> ResetNotificationLayoutToDefault(string id)
        {
            var layout = await _layoutService.GetNoCloneAsync(id);
            if (layout == null || !layout.IsPredefined)
            {
                return NotFound();
            }

            // If id == name, the layout is predefined-only with no DB override — nothing to delete.
            if (layout.Id == layout.Name)
            {
                return NoContent();
            }

            await _layoutService.DeleteAsync(new[] { id });
            return NoContent();
        }

        private async Task AddCurrentDefaultLayoutAsync(List<NotificationLayout> layouts)
        {
            var layoutSearchResult = await _layoutSearchService.SearchAsync(new NotificationLayoutSearchCriteria() { IsDefault = true });
            var defaultLayout = layoutSearchResult.Results.FirstOrDefault();

            if (defaultLayout != null)
            {
                defaultLayout.IsDefault = false;
                layouts.Add(defaultLayout);
            }
        }
    }
}
