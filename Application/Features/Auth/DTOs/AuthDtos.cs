namespace Application.Features.Auth.DTOs
{
    public class AuthResponse
    {
        public string Token { get; set; } = string.Empty;
        public string RefreshToken { get; set; } = string.Empty;
        public int UserId { get; set; }
        public string UserName { get; set; } = string.Empty;
        public List<string> Roles { get; set; } = new List<string>();
        /// <summary>AppRole enum int used for this login: Customer=1, SuperAdmin=2, Merchant=3, Delivery=4.</summary>
        public int Role { get; set; }
        public int? CustomerId { get; set; }
        public int? MerchantId { get; set; }
        public int? DeliveryId { get; set; }
        public int? EmployeeId { get; set; }
        public string? PersonalImage { get; set; }
        public int? CityId { get; set; }
        public string? CityName { get; set; }
        /// <summary>Admin / merchant panel sub-role (null for customer and delivery).</summary>
        public int? SubRoleId { get; set; }
        public string? SubRoleName { get; set; }
        public string? SubRoleNameAr { get; set; }
        /// <summary>True for the merchant account owner.</summary>
        public bool IsOwner { get; set; }
        /// <summary>Permission names, e.g. "Admin.Orders.View".</summary>
        public List<string> Permissions { get; set; } = new List<string>();
    }

    /// <summary>Current sub-role and permissions of the signed-in admin / merchant user.</summary>
    public class AccessResponse
    {
        /// <summary>AppRole enum int of the panel: SuperAdmin=2, Merchant=3.</summary>
        public int Role { get; set; }
        public int? SubRoleId { get; set; }
        public string? SubRoleName { get; set; }
        public string? SubRoleNameAr { get; set; }
        public bool IsFullAccess { get; set; }
        public bool IsOwner { get; set; }
        public int? MerchantId { get; set; }
        public List<string> Permissions { get; set; } = new List<string>();
    }

    /// <summary>
    /// Google / Apple sign-in. When <see cref="RequiresProfile"/> is false this is the normal customer
    /// login payload. When it is true there is no account yet: token fields are empty and the app
    /// collects the profile (prefilled with <see cref="Email"/> / <see cref="FullName"/>) and calls
    /// external-register.
    /// </summary>
    public class ExternalLoginResponse : AuthResponse
    {
        public bool RequiresProfile { get; set; }
        public string? Email { get; set; }
        public string? FullName { get; set; }
    }

    public class RegisterResponse
    {
        public int UserId { get; set; }
        public int? CustomerId { get; set; }
        public int? MerchantId { get; set; }
        public int? DeliveryId { get; set; }
        public string Message { get; set; } = string.Empty;
        /// <summary>True: the customer must enter the code (Activate) before signing in.</summary>
        public bool RequiresCode { get; set; }
        /// <summary>"sms" or "email": where the code went. Null when no code was sent.</summary>
        public string? SentBy { get; set; }
        /// <summary>The code can also be sent by email (ResendActivationCode with sendBy = 1).</summary>
        public bool CanSendByEmail { get; set; }
    }

    public class RefreshTokenResponse
    {
        public string Token { get; set; } = string.Empty;
        public string RefreshToken { get; set; } = string.Empty;
    }

    /// <summary>Where a one-time code went and whether email can be used for the next one.</summary>
    public class CodeSentResponse : MessageResponse
    {
        /// <summary>"sms" or "email".</summary>
        public string SentBy { get; set; } = string.Empty;
        public bool CanSendByEmail { get; set; }
        /// <summary>Account email with most of it hidden (mo***@gmail.com). Null when the account has none.</summary>
        public string? EmailHint { get; set; }
    }

    public class MessageResponse
    {
        public string Message { get; set; } = string.Empty;
    }
}
