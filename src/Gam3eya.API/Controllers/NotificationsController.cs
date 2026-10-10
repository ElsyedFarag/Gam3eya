using Gam3eya.API.Common;
using Gam3eya.Application.Features.Notifications.Commands.MarkAllNotificationsRead;
using Gam3eya.Application.Features.Notifications.Commands.MarkNotificationRead;
using Gam3eya.Application.Features.Notifications.Commands.SubscribeToPush;
using Gam3eya.Application.Features.Notifications.Commands.UnsubscribeFromPush;
using Gam3eya.Application.Features.Notifications.Dtos;
using Gam3eya.Application.Features.Notifications.Queries.GetNotifications;
using Gam3eya.Application.Features.Notifications.Queries.GetVapidPublicKey;
using Gam3eya.Contracts.Responses;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Gam3eya.API.Controllers
{
    [Route("api/notifications")]
    [Authorize]
    public class NotificationsController : ApiControllerBase
    {
        private readonly IMediator _mediator;

        public NotificationsController(IMediator mediator)
        {
            _mediator = mediator;
        }

        /// <summary>Lists the caller's own notifications, paginated, optionally filtered by read state.</summary>
        [HttpGet]
        [ProducesResponseType(typeof(ApiResponse<PaginatedResponse<NotificationResponse>>), StatusCodes.Status200OK)]
        public async Task<IActionResult> GetNotifications(
            [FromQuery] NotificationQueryParameters parameters,
            CancellationToken cancellationToken)
        {
            var query = new GetNotificationsQuery(parameters.PageNumber, parameters.PageSize, parameters.IsRead);

            var result = await _mediator.Send(query, cancellationToken);

            return Success(result, "Notifications retrieved successfully.");
        }

        /// <summary>
        /// Marks a single notification as read. Idempotent. 404 for both a
        /// nonexistent notification and one that belongs to someone else.
        /// </summary>
        [HttpPost("{id:guid}/read")]
        [ProducesResponseType(typeof(ApiResponse<NotificationResponse>), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status404NotFound)]
        public async Task<IActionResult> MarkAsRead(Guid id, CancellationToken cancellationToken)
        {
            var result = await _mediator.Send(new MarkNotificationReadCommand(id), cancellationToken);

            return Success(result, "Notification marked as read.");
        }

        /// <summary>Marks every unread notification belonging to the caller as read.</summary>
        [HttpPost("read-all")]
        [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status200OK)]
        public async Task<IActionResult> MarkAllAsRead(CancellationToken cancellationToken)
        {
            var updatedCount = await _mediator.Send(new MarkAllNotificationsReadCommand(), cancellationToken);

            return Success<int>(updatedCount ,$"{updatedCount} notification(s) marked as read.");
        }

        /// <summary>
        /// The public half of this API's VAPID key pair - safe to expose
        /// with no auth, that's the whole point of it being "public"; the
        /// frontend passes it verbatim as PushManager.subscribe()'s
        /// applicationServerKey.
        /// </summary>
        [HttpGet("push/vapid-public-key")]
        [AllowAnonymous]
        [ProducesResponseType(typeof(ApiResponse<string>), StatusCodes.Status200OK)]
        public async Task<IActionResult> GetVapidPublicKey(CancellationToken cancellationToken)
        {
            var result = await _mediator.Send(new GetVapidPublicKeyQuery(), cancellationToken);

            // The key belongs in `data`, not `message` - the frontend reads
            // response.data.data and passes it to PushManager.subscribe().
            return Success(data: result);
        }

        /// <summary>Registers (or refreshes) the caller's browser push subscription.</summary>
        [HttpPost("push/subscriptions")]
        [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status400BadRequest)]
        public async Task<IActionResult> SubscribeToPush(
            SubscribeToPushCommand command,
            CancellationToken cancellationToken)
        {
            await _mediator.Send(command, cancellationToken);

            return Success(message: "تم تفعيل الإشعارات الفورية.");
        }

        /// <summary>
        /// Removes a browser push subscription. Deliberately
        /// <c>[AllowAnonymous]</c> - see UnsubscribeFromPushCommand's doc
        /// comment for why an authenticated user isn't required to know
        /// their own endpoint back.
        /// </summary>
        [HttpDelete("push/subscriptions")]
        [AllowAnonymous]
        [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status200OK)]
        public async Task<IActionResult> UnsubscribeFromPush(
            [FromQuery] string endpoint,
            CancellationToken cancellationToken)
        {
            await _mediator.Send(new UnsubscribeFromPushCommand(endpoint), cancellationToken);

            return Success(message: "تم إيقاف الإشعارات الفورية.");
        }
    }
}
