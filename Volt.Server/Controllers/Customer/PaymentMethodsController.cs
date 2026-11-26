using Application.Features.PaymentMethods.DTOs;
using Application.Features.PaymentMethods.Query.GetEnabledPaymentMethodsQuery;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Presentation.Response;

namespace Volt.Server.Controllers.Customer
{
    [Route("api/customer/[controller]")]
    [ApiController]
    [AllowAnonymous]
    public class PaymentMethodsController : ControllerBase
    {
        private readonly IMediator _mediator;

        public PaymentMethodsController(IMediator mediator)
        {
            _mediator = mediator;
        }

        /// <summary>Anonymous: the payment methods the admin has enabled, in display order. `method` is the PaymentMethodId to send.</summary>
        [HttpGet]
        [ProducesResponseType(typeof(List<PaymentMethodOptionDto>), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(ProblemDetail), StatusCodes.Status400BadRequest)]
        public async Task<IActionResult> Get()
        {
            var result = await _mediator.Send(new GetEnabledPaymentMethodsQuery());
            if (result.IsFailure)
            {
                return BadRequest(ProblemDetail.CreateProblemDetail(result.Error));
            }
            return Ok(result.Value);
        }
    }
}
