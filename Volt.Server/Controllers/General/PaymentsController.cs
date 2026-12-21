using Application.Features.PaymentMethods.SuperPay;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Net;
using System.Text;

namespace Volt.Server.Controllers.General
{
    /// <summary>SuperPay calls: the webhook it notifies payment results on, and the page it sends the customer back to.</summary>
    [Route("api/payments")]
    [ApiController]
    [AllowAnonymous]
    [ApiExplorerSettings(IgnoreApi = true)]
    public class PaymentsController : ControllerBase
    {
        private readonly IMediator _mediator;
        private readonly ILogger<PaymentsController> _logger;

        public PaymentsController(IMediator mediator, ILogger<PaymentsController> logger)
        {
            _mediator = mediator;
            _logger = logger;
        }

        /// <summary>SuperPay webhook (whitelisted as https://yallascoot.com/api/payments/webhook). Accepts JSON or form bodies.</summary>
        [HttpPost("webhook")]
        [HttpGet("webhook")]
        public async Task<IActionResult> Webhook()
        {
            string body;
            using (var reader = new StreamReader(Request.Body, Encoding.UTF8))
                body = await reader.ReadToEndAsync();

            var signatureHeader = Request.Headers["signature"].FirstOrDefault()
                ?? Request.Headers["x-signature"].FirstOrDefault();

            var result = await _mediator.Send(new HandleSuperPayWebhookCommand(body, Request.ContentType, signatureHeader, Request.QueryString.Value));
            if (result.IsFailure)
            {
                _logger.LogWarning("SuperPay webhook rejected: {Error}. Query: {Query} Body: {Body}", result.Error, Request.QueryString.Value, body);
                return BadRequest(new { status = "rejected", message = result.Error });
            }

            _logger.LogInformation("SuperPay webhook: {Outcome}", result.Value);
            return Ok(new { status = "ok" });
        }

        /// <summary>
        /// Where SuperPay sends the customer after the checkout page. The app's webview closes on this address and
        /// asks the order's PaymentStatus; a browser just sees a short message. The query string is not trusted.
        /// </summary>
        [HttpGet("superpay/return")]
        [HttpPost("superpay/return")]
        public ContentResult Return([FromQuery] string? result)
        {
            var failed = string.Equals(result, "failure", StringComparison.OrdinalIgnoreCase);
            var title = failed ? "Payment not completed · لم تكتمل عملية الدفع" : "Thank you · شكرًا لك";
            var text = failed
                ? "You can try again from the YallaScoot app. · يمكنك المحاولة مرة أخرى من تطبيق YallaScoot."
                : "Return to the YallaScoot app to see your order. · عد إلى تطبيق YallaScoot لمتابعة طلبك.";

            var html = $"<!DOCTYPE html><html><head><meta charset=\"utf-8\"><meta name=\"viewport\" content=\"width=device-width,initial-scale=1\">" +
                       $"<title>YallaScoot</title></head><body style=\"font-family:system-ui,sans-serif;text-align:center;padding:48px 24px;color:#1e293b\">" +
                       $"<h2 style=\"color:#E10600\">{WebUtility.HtmlEncode(title)}</h2><p>{WebUtility.HtmlEncode(text)}</p></body></html>";
            return Content(html, "text/html; charset=utf-8");
        }
    }
}
