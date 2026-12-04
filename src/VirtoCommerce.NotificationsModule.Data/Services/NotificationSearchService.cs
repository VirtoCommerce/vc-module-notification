using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using VirtoCommerce.NotificationsModule.Core.Model;
using VirtoCommerce.NotificationsModule.Core.Services;
using VirtoCommerce.NotificationsModule.Data.Caching;
using VirtoCommerce.NotificationsModule.Data.Model;
using VirtoCommerce.NotificationsModule.Data.Repositories;
using VirtoCommerce.Platform.Core.Caching;
using VirtoCommerce.Platform.Core.Common;
using VirtoCommerce.Platform.Data.Infrastructure;

namespace VirtoCommerce.NotificationsModule.Data.Services
{
    public class NotificationSearchService : INotificationSearchService
    {
        /// <summary>
        /// Largest page a search returns.
        /// </summary>
        public const int MaxTake = 1000;

        /// <summary>
        /// Longest tenant or type value that can match a stored notification.
        /// </summary>
        public const int MaxIdentifierLength = 128;

        public const int MaxKeywordLength = 256;

        private readonly Func<INotificationRepository> _repositoryFactory;
        private readonly INotificationService _notificationService;
        private readonly IPlatformMemoryCache _platformMemoryCache;

        public NotificationSearchService(Func<INotificationRepository> repositoryFactory, INotificationService notificationService,
            IPlatformMemoryCache platformMemoryCache)
        {
            _repositoryFactory = repositoryFactory;
            _notificationService = notificationService;
            _platformMemoryCache = platformMemoryCache;
        }

        public Task<NotificationSearchResult> SearchNotificationsAsync(NotificationSearchCriteria criteria)
        {
            ArgumentNullException.ThrowIfNull(criteria);

            if (!NormalizeCriteria(criteria))
            {
                return Task.FromResult(AbstractTypeFactory<NotificationSearchResult>.TryCreateInstance());
            }

            return SearchNotificationsInternalAsync(criteria);
        }

        private async Task<NotificationSearchResult> SearchNotificationsInternalAsync(NotificationSearchCriteria criteria)
        {
            var cacheKey = CacheKey.With(GetType(), nameof(SearchNotificationsAsync), criteria.GetCacheKey());
            var notificationSearchResult = await _platformMemoryCache.GetOrCreateExclusiveAsync(cacheKey, async (cacheEntry) =>
            {
                cacheEntry.AddExpirationToken(NotificationSearchCacheRegion.CreateChangeToken());

                var result = AbstractTypeFactory<NotificationSearchResult>.TryCreateInstance();

                var sortInfos = BuildSortExpression(criteria);

                using (var repository = _repositoryFactory())
                {
                    //Optimize performance and CPU usage
                    repository.DisableChangesTracking();

                    var query = BuildQuery(repository, criteria, sortInfos);
                    result.TotalCount = await query.CountAsync();

                    if (criteria.Take > 0)
                    {
                        var notificationIds = await query.OrderBySortInfos(sortInfos).ThenBy(x => x.Id)
                                                         .Select(x => x.Id)
                                                         .Skip(criteria.Skip).Take(criteria.Take)
                                                         .ToArrayAsync();
                        var unorderedResults = await _notificationService.GetByIdsAsync(notificationIds, criteria.ResponseGroup);
                        result.Results = unorderedResults.OrderBy(x => Array.IndexOf(notificationIds, x.Id)).ToArray();

                        foreach (var notification in result.Results)
                        {
                            notification.ReduceDetails(criteria.ResponseGroup);
                        }
                    }
                }

                return result;
            });

            return notificationSearchResult.Clone() as NotificationSearchResult;
        }

        /// <summary>
        /// Brings the criteria to bounded values, so the result cache holds one entry per distinct search, not per request.
        /// Returns <c>false</c> when nothing can match.
        /// </summary>
        protected virtual bool NormalizeCriteria(NotificationSearchCriteria criteria)
        {
            if (IsTooLong(criteria.TenantId) || IsTooLong(criteria.TenantType) || IsTooLong(criteria.NotificationType))
            {
                return false;
            }

            criteria.Take = Math.Clamp(criteria.Take, 0, MaxTake);
            criteria.Skip = Math.Max(criteria.Skip, 0);
            criteria.Keyword = NormalizeKeyword(criteria.Keyword);

            return true;
        }

        private static bool IsTooLong(string identifier)
        {
            return identifier?.Length > MaxIdentifierLength;
        }

        /// <summary>
        /// A keyword without words filters nothing, so it is the same search as no keyword.
        /// </summary>
        private static string NormalizeKeyword(string keyword)
        {
            if (string.IsNullOrEmpty(keyword))
            {
                return null;
            }

            if (keyword.Length > MaxKeywordLength)
            {
                keyword = keyword[..MaxKeywordLength];
            }

            return GetKeywordWords(keyword).Length == 0 ? null : keyword;
        }

        private static string[] GetKeywordWords(string keyword)
        {
            return Regex
                .Split(keyword, @"\W", RegexOptions.None, TimeSpan.FromSeconds(1))
                .Where(x => !string.IsNullOrWhiteSpace(x))
                .ToArray();
        }

        protected virtual IQueryable<NotificationEntity> BuildQuery(INotificationRepository repository, NotificationSearchCriteria criteria, IEnumerable<SortInfo> sortInfos)
        {
            var query = repository.Notifications;

            if (!string.IsNullOrEmpty(criteria.NotificationType))
            {
                var notificationType = GetNotificationType(criteria.NotificationType);
                query = query.Where(x => x.Type == notificationType);
            }

            if (!criteria.Kinds.IsNullOrEmpty())
            {
                query = query.Where(x => criteria.Kinds.Contains(x.Kind));
            }

            query = query.Where(x => x.TenantId == criteria.TenantId);
            query = query.Where(x => x.TenantType == criteria.TenantType);

            if (!string.IsNullOrEmpty(criteria.Keyword))
            {
                foreach (var word in GetKeywordWords(criteria.Keyword))
                {
                    query = query.Where(x => x.Type.Contains(word));
                }
            }

            if (criteria.IsActive)
            {
                query = query.Where(x => x.IsActive == null || x.IsActive.Value);
            }

            query = query.OrderBySortInfos(sortInfos);
            return query;
        }

        protected virtual IList<SortInfo> BuildSortExpression(NotificationSearchCriteria criteria)
        {
            var sortInfos = criteria.SortInfos;
            if (sortInfos.IsNullOrEmpty())
            {
                sortInfos = new[]
                {
                    new SortInfo
                    {
                        SortColumn = nameof(NotificationEntity.Type)
                    }
                };
            }
            return sortInfos;
        }

        protected virtual string GetNotificationType(string notificationType)
        {
            var typeInfo = AbstractTypeFactory<Notification>.FindTypeInfoByName(notificationType);
            var notification = GetTransientNotifications()
                               .FirstOrDefault(x => (typeInfo != null && x.GetType().Equals(typeInfo.Type))
                                                  || x.Alias.EqualsIgnoreCase(notificationType));
            return notification?.Type;
        }

        private Notification[] GetTransientNotifications()
        {
            var cacheKey = CacheKey.With(GetType(), nameof(GetTransientNotifications));
            return _platformMemoryCache.GetOrCreateExclusive(cacheKey, (cacheEntry) =>
            {
                cacheEntry.AddExpirationToken(NotificationTypesCacheRegion.CreateChangeToken());
                return AbstractTypeFactory<Notification>.AllTypeInfos.Select(x =>
                {
                    return AbstractTypeFactory<Notification>.TryCreateInstance(x.Type.Name);
                }).ToArray();
            });

        }
    }
}
