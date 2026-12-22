using CSharpFunctionalExtensions;

namespace Application.Features.Auth.Command.ForgetPasswordCommand
{
    public class ForgetPasswordCommandValidator
    {
        public Task<Result> ValidateAsync(ForgetPasswordCommand request, CancellationToken cancellationToken)
            => Task.FromResult(Application.Common.MobileNumberPolicy.Validate(request.MobileNumber));
    }
}
