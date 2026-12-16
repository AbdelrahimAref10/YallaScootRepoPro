using Application.Features.PanicAlerts.Command.CreatePanicAlertCommand;
using Application.Features.PanicAlerts.DTOs;
using Application.Features.PanicAlerts.Query.GetPanicSettingsQuery;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Presentation.Response;

namespace Volt.Server.Controllers.Customer
{
    [Route("api/customer/[controller]")]
    [ApiController]
    [Authorize]
    public class PanicController : ControllerBase
    {
        private readonly IMediator _mediator;

        public PanicController(IMediator mediator)
        {
            _mediator = mediator;
        }

        /// <summary>The emergency number the panic screen offers to call (empty when not set).</summary>
        [HttpGet("Settings")]
        [ProducesResponseType(typeof(PanicSettingsDto), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(ProblemDetail), StatusCodes.Status400BadRequest)]
        public async Task<IActionResult> GetSettings()
        {
            var result = await _mediator.Send(new GetPanicSettingsQuery());
            if (result.IsFailure)
            {
                return BadRequest(ProblemDetail.CreateProblemDetail(result.Error));
            }
            return Ok(result.Value);
        }

        /// <summary>Raises a panic alert: saved, and every admin is notified with the customer, order and map link.</summary>
        [HttpPost]
        [ProducesResponseType(typeof(PanicAlertCreatedDto), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(ProblemDetail), StatusCodes.Status400BadRequest)]
        public async Task<IActionResult> Create([FromBody] CreatePanicAlertCommand command)
        {
            var result = await _mediator.Send(command);
            if (result.IsFailure)
            {
                return BadRequest(ProblemDetail.CreateProblemDetail(result.Error));
            }
            return Ok(result.Value);
        }
    }
}
