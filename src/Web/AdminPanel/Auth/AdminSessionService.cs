// <copyright file="AdminSessionService.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Web.AdminPanel.Auth;

using System.Threading;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Options;

/// <summary>
/// Tells how long the session of a request lasts, and extends it.
/// </summary>
/// <param name="cookieOptions">The options of the authentication cookie.</param>
/// <param name="principalValidator">The validator, so that the session of a disabled user can't be extended.</param>
public sealed class AdminSessionService(IOptionsMonitor<CookieAuthenticationOptions> cookieOptions, AdminPrincipalValidator principalValidator)
{
    /// <summary>
    /// The maximum time between the warning and the end of the session.
    /// </summary>
    private static readonly TimeSpan MaximumWarningTime = TimeSpan.FromMinutes(5);

    /// <summary>
    /// Gets the state of the session, without extending it.
    /// </summary>
    /// <param name="httpContext">The context of the request.</param>
    /// <returns>The state of the session.</returns>
    public async Task<AdminSessionState> GetStateAsync(HttpContext httpContext)
    {
        var result = await httpContext.AuthenticateAsync(CookieAuthenticationDefaults.AuthenticationScheme).ConfigureAwait(false);
        var remaining = result is { Succeeded: true, Properties.ExpiresUtc: { } expiration } ? expiration - this.GetNow() : TimeSpan.Zero;
        return this.CreateState(remaining);
    }

    /// <summary>
    /// Starts the time of the session again, if there is a session and its user is still valid.
    /// </summary>
    /// <param name="httpContext">The context of the request.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The new state of the session.</returns>
    public async Task<AdminSessionState> ExtendAsync(HttpContext httpContext, CancellationToken cancellationToken)
    {
        var result = await httpContext.AuthenticateAsync(CookieAuthenticationDefaults.AuthenticationScheme).ConfigureAwait(false);
        if (!result.Succeeded)
        {
            return this.CreateState(TimeSpan.Zero);
        }

        if (!await principalValidator.IsValidAsync(result.Principal, cancellationToken).ConfigureAwait(false))
        {
            // Otherwise, the cookie would be accepted until it expires.
            await httpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme).ConfigureAwait(false);
            return this.CreateState(TimeSpan.Zero);
        }

        var properties = new AuthenticationProperties { IsPersistent = result.Properties.IsPersistent };
        await httpContext.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, result.Principal, properties).ConfigureAwait(false);
        return this.CreateState(this.GetOptions().ExpireTimeSpan);
    }

    private CookieAuthenticationOptions GetOptions() => cookieOptions.Get(CookieAuthenticationDefaults.AuthenticationScheme);

    private DateTimeOffset GetNow() => (this.GetOptions().TimeProvider ?? TimeProvider.System).GetUtcNow();

    private AdminSessionState CreateState(TimeSpan remaining)
    {
        // A short session would show the warning all the time otherwise.
        var quarter = this.GetOptions().ExpireTimeSpan / 4;
        var warningTime = quarter < MaximumWarningTime ? quarter : MaximumWarningTime;
        return new((int)Math.Max(0, remaining.TotalSeconds), (int)warningTime.TotalSeconds);
    }
}
