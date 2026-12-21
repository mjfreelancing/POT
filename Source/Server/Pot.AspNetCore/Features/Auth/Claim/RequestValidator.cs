using AllOverIt.Validation.Extensions;
using Pot.AspNetCore.Concerns.Validation;
using Pot.AspNetCore.Concerns.Validation.Validators;

namespace Pot.AspNetCore.Features.Auth.Claim;

internal sealed class RequestValidator : PotValidatorBase<Request>
{
    public RequestValidator()
    {
        RuleFor(request => request.Token).IsNotEmpty();
        RuleFor(request => request.Password).SetValidator(new StrongPasswordValidator());
    }
}
