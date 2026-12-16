using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Nexora.BuildingBlocks.Endpoints;
using Nexora.BuildingBlocks.Http;
using Nexora.BuildingBlocks.RateLimiting;
using Nexora.BuildingBlocks.Validation;
using Nexora.Modules.Identity.Application;

namespace Nexora.Modules.Identity.Endpoints;

/// <summary>Endpoints of AUTH README §3 implemented in M1 (AUTH-001…004).</summary>
internal sealed class AuthEndpoints : IEndpoint
{
    public void Map(IEndpointRouteBuilder app)
    {
        var auth = app.MapGroup("/auth").WithTags("Auth");

        auth.MapGet("/csrf", (HttpContext http) =>
            {
                Antiforgery.IssueTokens(http);
                return TypedResults.NoContent();
            })
            .WithName("GetCsrfToken")
            .WithSummary("Issues the antiforgery token pair (cookie XSRF-TOKEN).")
            .AllowAnonymous();

        auth.MapPost("/signup", (SignupRequest request, SignupHandler handler, CancellationToken ct) => handler.HandleAsync(request, ct))
            .WithName("Signup")
            .WithSummary("AUTH-001: creates a pending account and sends the verification e-mail. Always 202.")
            .WithValidation<SignupRequest>()
            .RequireRateLimiting(RateLimitPolicies.Signup)
            .Produces<AcceptedResponse>(StatusCodes.Status202Accepted)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status429TooManyRequests)
            .AllowAnonymous();

        auth.MapPost("/email/verify", (VerifyEmailRequest request, VerifyEmailHandler handler, CancellationToken ct) => handler.HandleAsync(request, ct))
            .WithName("VerifyEmail")
            .WithSummary("AUTH-002: confirms the e-mail with the one-time token.")
            .WithValidation<VerifyEmailRequest>()
            .RequireRateLimiting(RateLimitPolicies.TokenIp)
            .Produces<VerifyEmailResponse>()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .AllowAnonymous();

        auth.MapPost("/email/resend", (ResendVerificationRequest request, ResendVerificationHandler handler, CancellationToken ct) => handler.HandleAsync(request, ct))
            .WithName("ResendVerificationEmail")
            .WithSummary("AUTH-002: sends a new verification link to a pending account. Always 202.")
            .WithValidation<ResendVerificationRequest>()
            .RequireRateLimiting(RateLimitPolicies.EmailIp)
            .Produces<AcceptedResponse>(StatusCodes.Status202Accepted)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .AllowAnonymous();

        auth.MapPost("/login", (LoginRequest request, LoginHandler handler, HttpContext http, CancellationToken ct) => handler.HandleAsync(request, http, ct))
            .WithName("Login")
            .WithSummary("AUTH-003: password login; sets the session cookies.")
            .WithValidation<LoginRequest>()
            .RequireRateLimiting(RateLimitPolicies.LoginIp)
            .Produces<LoginResponse>()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status429TooManyRequests)
            .AllowAnonymous();

        auth.MapPost("/logout", (LogoutHandler handler, HttpContext http, CancellationToken ct) => handler.HandleAsync(http, ct))
            .WithName("Logout")
            .WithSummary("AUTH-003: revokes the current session and clears cookies. Idempotent.")
            .Produces(StatusCodes.Status204NoContent)
            .AllowAnonymous();

        auth.MapGet("/me", (MeHandler handler, CancellationToken ct) => handler.HandleAsync(ct))
            .WithName("GetCurrentUser")
            .WithSummary("AUTH-003: the authenticated user.")
            .Produces<MeResponse>()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .RequireAuthorization();

        auth.MapPost("/password/forgot", (ForgotPasswordRequest request, ForgotPasswordHandler handler, CancellationToken ct) => handler.HandleAsync(request, ct))
            .WithName("ForgotPassword")
            .WithSummary("AUTH-004: sends a password reset link. Always 202.")
            .WithValidation<ForgotPasswordRequest>()
            .RequireRateLimiting(RateLimitPolicies.EmailIp)
            .Produces<AcceptedResponse>(StatusCodes.Status202Accepted)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .AllowAnonymous();

        auth.MapPost("/password/reset", (ResetPasswordRequest request, ResetPasswordHandler handler, CancellationToken ct) => handler.HandleAsync(request, ct))
            .WithName("ResetPassword")
            .WithSummary("AUTH-004: sets a new password with the reset token and revokes every session.")
            .WithValidation<ResetPasswordRequest>()
            .RequireRateLimiting(RateLimitPolicies.TokenIp)
            .Produces(StatusCodes.Status204NoContent)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .AllowAnonymous();

        auth.MapPost("/password/change", (ChangePasswordRequest request, ChangePasswordHandler handler, HttpContext http, CancellationToken ct) => handler.HandleAsync(request, http, ct))
            .WithName("ChangePassword")
            .WithSummary("AUTH-004: changes the password; other sessions are revoked.")
            .WithValidation<ChangePasswordRequest>()
            .RequireRateLimiting(RateLimitPolicies.Authenticated)
            .Produces(StatusCodes.Status204NoContent)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status429TooManyRequests)
            .RequireAuthorization();
    }
}
