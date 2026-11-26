using Application.Common;
using Application.Features.PanicAlerts.Command.ResolvePanicAlertCommand;
using Application.Features.PanicAlerts.Command.UpdatePanicSettingsCommand;
using Application.Features.PanicAlerts.DTOs;
using Application.Features.PanicAlerts.Query.GetOpenPanicAlertsCountQuery;
using Application.Features.PanicAlerts.Query.GetPanicAlertsQuery;
using Application.Features.PanicAlerts.Query.GetPanicSettingsQuery;
using Domain.Authorization;
using Domain.Enums;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Presentation.Authorization;
using Presentation.Response;

namespace Volt.Server.Controllers.Admin
{
    [Route("api/admin/[controller]")]
    [ApiController]
    [Authorize(Roles = AppRoleNames.SuperAdmin)]
    public class AdminPanicAlertController : ControllerBase
    {
        private readonly IMediator _mediator;

        public AdminPanicAlertController(IMediator mediator)
        {
            _mediator = mediator;
        }

        /// <summary>Open alerts first, newest first. Optional status filter: Open=0, Resolved=1.</summary>
        [HasPermission(Permissions.Admin.PanicAlerts.View)]
        [HttpGet]
        [ProducesResponseType(typeof(PagedResult<AdminPanicAlertDto>), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(ProblemDetail), StatusCodes.Status400BadRequest)]
        public async Task<IActionResult> GetAll(
            [FromQuery] int pageNumber = 1,
            [FromQuery] int pageSize = 20,
            [FromQuery] PanicAlertStatus? status = null)
        {
            var result = await _mediator.Send(new GetPanicAlertsQuery
            {
                PageNumber = pageNumber,
                PageSize = pageSize,
                Status = status
            });
            if (result.IsFailure)
            {
                return BadRequest(ProblemDetail.CreateProblemDetail(result.Error));
            }
            return Ok(result.Value);
        }

        /// <summary>Number of open alerts (menu badge).</summary>
        [HasPermission(Permissions.Admin.PanicAlerts.View)]
        [HttpGet("OpenCount")]
        [ProducesResponseType(typeof(int), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(ProblemDetail), StatusCodes.Status400BadRequest)]
        public async Task<IActionResult> GetOpenCount()
        {
            var result = await _mediator.Send(new GetOpenPanicAlertsCountQuery());
            if (result.IsFailure)
            {
                return BadRequest(ProblemDetail.CreateProblemDetail(result.Error));
            }
            return Ok(result.Value);
        }

        [HasPermission(Permissions.Admin.PanicAlerts.Edit)]
        [HttpPost("{id:int}/Resolve")]
        [ProducesResponseType(typeof(bool), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(ProblemDetail), StatusCodes.Status400BadRequest)]
        public async Task<IActionResult> Resolve(int id, [FromBody] ResolvePanicAlertCommand command)
        {
            command.PanicAlertId = id;
            var result = await _mediator.Send(command);
            if (result.IsFailure)
            {
                return BadRequest(ProblemDetail.CreateProblemDetail(result.Error));
            }
            return Ok(result.Value);
        }

        /// <summary>The emergency phone shown in the customer app (VO_AppSetting "EmergencyPhone").</summary>
        [HasPermission(Permissions.Admin.PanicAlerts.View)]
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

        [HasPermission(Permissions.Admin.PanicAlerts.Edit)]
        [HttpPut("Settings")]
        [ProducesResponseType(typeof(PanicSettingsDto), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(ProblemDetail), StatusCodes.Status400BadRequest)]
        public async Task<IActionResult> UpdateSettings([FromBody] UpdatePanicSettingsCommand command)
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
