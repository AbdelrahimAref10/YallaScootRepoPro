using Application.Common;
using Application.Features.Order.Command.CancelOrderCommand;
using Application.Features.Order.Command.ChangeOrderPaymentToCashCommand;
using Application.Features.Order.Command.CreateOrderCommand;
using Application.Features.Order.DTOs;
using Application.Features.Order.Query.GetCityFeesQuery;
using Application.Features.Order.Query.GetCustomerAvailableVehiclesQuery;
using Application.Features.Order.Query.GetCustomerOrderDeliveryFeesQuery;
using Application.Features.Order.Query.GetCustomerOrdersQuery;
using Application.Features.Order.Query.GetReservedVehiclePerSubCategoryQuery;
using Application.Features.PaymentMethods.SuperPay;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Presentation.Response;

namespace Volt.Server.Controllers.Customer
{
    [Route("api/customer/[controller]")]
    [ApiController]
    [Authorize]
    public class CustomerOrderController : ControllerBase
    {
        private readonly IMediator _mediator;

        public CustomerOrderController(IMediator mediator)
        {
            _mediator = mediator;
        }

        [HttpGet("CityFees")]
        [ProducesResponseType(typeof(CityFeesDto), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(ProblemDetail), StatusCodes.Status400BadRequest)]
        public async Task<IActionResult> GetCityFees()
        {
            var query = new GetCityFeesQuery();
            var result = await _mediator.Send(query);
            if (result.IsFailure)
            {
                return BadRequest(ProblemDetail.CreateProblemDetail(result.Error));
            }
            return Ok(result.Value);
        }

        /// <summary>
        /// Vehicles in subcategory for date range (excludes UnderMaintenance).
        /// Status: Available=0 / Reserved=1, plus ConflictingDates for reserved vehicles.
        /// </summary>
        [HttpGet("AvailableVehicles")]
        [ProducesResponseType(typeof(List<CustomerAvailableVehicleItemDto>), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(ProblemDetail), StatusCodes.Status400BadRequest)]
        public async Task<IActionResult> GetAvailableVehicles([FromQuery] GetCustomerAvailableVehiclesQuery query)
        {
            var result = await _mediator.Send(query);
            if (result.IsFailure)
            {
                return BadRequest(ProblemDetail.CreateProblemDetail(result.Error));
            }
            return Ok(result.Value);
        }

        [HttpPost("DeliveryFees")]
        [ProducesResponseType(typeof(CustomerOrderDeliveryFeesDto), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(ProblemDetail), StatusCodes.Status400BadRequest)]
        public async Task<IActionResult> GetDeliveryFees([FromBody] GetCustomerOrderDeliveryFeesQuery query)
        {
            var result = await _mediator.Send(query);
            if (result.IsFailure)
            {
                return BadRequest(ProblemDetail.CreateProblemDetail(result.Error));
            }
            return Ok(result.Value);
        }

        [HttpGet("ReservedVehiclePerSubCategory")]
        [ProducesResponseType(typeof(List<ReservedDateDto>), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(ProblemDetail), StatusCodes.Status400BadRequest)]
        public async Task<IActionResult> GetReservedVehiclePerSubCategory([FromQuery] int subCategoryId)
        {
            var query = new GetReservedVehiclePerSubCategoryQuery { SubCategoryId = subCategoryId };
            var result = await _mediator.Send(query);
            if (result.IsFailure)
            {
                return BadRequest(ProblemDetail.CreateProblemDetail(result.Error));
            }
            return Ok(result.Value);
        }

        [HttpPost]
        [ProducesResponseType(typeof(OrderDto), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(ProblemDetail), StatusCodes.Status400BadRequest)]
        public async Task<IActionResult> CreateOrder([FromBody] CreateOrderCommand command)
        {
            var result = await _mediator.Send(command);
            if (result.IsFailure)
            {
                return BadRequest(ProblemDetail.CreateProblemDetail(result.Error));
            }
            return Ok(result.Value);
        }

        [HttpGet("MyOrders")]
        [ProducesResponseType(typeof(PagedResult<OrderDto>), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(ProblemDetail), StatusCodes.Status400BadRequest)]
        public async Task<IActionResult> GetMyOrders([FromQuery] GetCustomerOrdersQuery query)
        {
            var result = await _mediator.Send(query);
            if (result.IsFailure)
            {
                return BadRequest(ProblemDetail.CreateProblemDetail(result.Error));
            }
            return Ok(result.Value);
        }

        /// <summary>One of my orders, with riders per vehicle trip (phone only while that trip is under way).</summary>
        [HttpGet("{orderId:int}")]
        [ProducesResponseType(typeof(OrderDto), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(ProblemDetail), StatusCodes.Status400BadRequest)]
        public async Task<IActionResult> GetMyOrder(int orderId)
        {
            var result = await _mediator.Send(new GetCustomerOrderByIdQuery { OrderId = orderId });
            if (result.IsFailure)
            {
                return BadRequest(ProblemDetail.CreateProblemDetail(result.Error));
            }
            return Ok(result.Value);
        }

        [HttpPost("{orderId}/Cancel")]
        [ProducesResponseType(typeof(bool), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(ProblemDetail), StatusCodes.Status400BadRequest)]
        public async Task<IActionResult> CancelOrder(int orderId)
        {
            var command = new CancelOrderCommand { OrderId = orderId };
            var result = await _mediator.Send(command);
            if (result.IsFailure)
            {
                return BadRequest(ProblemDetail.CreateProblemDetail(result.Error));
            }
            return Ok(result.Value);
        }

        /// <summary>
        /// Card orders: a new SuperPay checkout page for this unpaid order (the first one comes with the create
        /// response). Open PaymentUrl in a webview; it ends on ReturnUrl, then ask PaymentStatus.
        /// </summary>
        [HttpPost("{orderId:int}/CardPayment")]
        [ProducesResponseType(typeof(CardPaymentLinkDto), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(ProblemDetail), StatusCodes.Status400BadRequest)]
        public async Task<IActionResult> StartCardPayment(int orderId, [FromQuery] string? language)
        {
            var result = await _mediator.Send(new StartCardPaymentCommand { OrderId = orderId, Language = language });
            if (result.IsFailure)
            {
                return BadRequest(ProblemDetail.CreateProblemDetail(result.Error));
            }
            return Ok(result.Value);
        }

        /// <summary>
        /// Card orders whose payment did not go through: pay in cash on delivery instead (refused once the
        /// card payment went through, a vehicle reached the customer, or the customer may not pay cash).
        /// </summary>
        [HttpPost("{orderId:int}/PayCash")]
        [ProducesResponseType(typeof(bool), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(ProblemDetail), StatusCodes.Status400BadRequest)]
        public async Task<IActionResult> PayInCash(int orderId)
        {
            var result = await _mediator.Send(new CustomerPayOrderInCashCommand(orderId));
            if (result.IsFailure)
            {
                return BadRequest(ProblemDetail.CreateProblemDetail(result.Error));
            }
            return Ok(result.Value);
        }

        /// <summary>Payment state of this order of the customer's (Pending=0, Paid=1, Failed=2, Refunded=3). SuperPay's webhook sets it.</summary>
        [HttpGet("{orderId:int}/PaymentStatus")]
        [ProducesResponseType(typeof(CardPaymentStatusDto), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(ProblemDetail), StatusCodes.Status400BadRequest)]
        public async Task<IActionResult> GetPaymentStatus(int orderId)
        {
            var result = await _mediator.Send(new GetCardPaymentStatusQuery(orderId));
            if (result.IsFailure)
            {
                return BadRequest(ProblemDetail.CreateProblemDetail(result.Error));
            }
            return Ok(result.Value);
        }
    }
}
