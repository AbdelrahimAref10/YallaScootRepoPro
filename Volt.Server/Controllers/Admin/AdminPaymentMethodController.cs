using Application.Features.PaymentMethods.Command.UpdatePaymentMethodCommand;
using Application.Features.PaymentMethods.DTOs;
using Application.Features.PaymentMethods.Query.GetAdminPaymentMethodsQuery;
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
    public class AdminPaymentMethodController : ControllerBase
    {
        private readonly IMediator _mediator;

        public AdminPaymentMethodController(IMediator mediator)
        {
            _mediator = mediator;
        }

        [HasPermission(Permissions.Admin.PaymentMethods.View)]
        [HttpGet]
        [ProducesResponseType(typeof(List<AdminPaymentMethodDto>), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(ProblemDetail), StatusCodes.Status400BadRequest)]
        public async Task<IActionResult> GetAll()
        {
            var result = await _mediator.Send(new GetAdminPaymentMethodsQuery());
            if (result.IsFailure)
            {
                return BadRequest(ProblemDetail.CreateProblemDetail(result.Error));
            }
            return Ok(result.Value);
        }

        /// <summary>Updates one method by its PaymentMethod enum int (Cash=0, PayPal=1).</summary>
        [HasPermission(Permissions.Admin.PaymentMethods.Edit)]
        [HttpPut("{method:int}")]
        [ProducesResponseType(typeof(AdminPaymentMethodDto), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(ProblemDetail), StatusCodes.Status400BadRequest)]
        public async Task<IActionResult> Update(int method, [FromBody] UpdatePaymentMethodCommand command)
        {
            command.Method = method;
            var result = await _mediator.Send(command);
            if (result.IsFailure)
            {
                return BadRequest(ProblemDetail.CreateProblemDetail(result.Error));
            }
            return Ok(result.Value);
        }
    }
}
