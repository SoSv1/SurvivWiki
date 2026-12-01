using Microsoft.AspNetCore.Identity;

namespace SurviveWiki.Data;

/// <summary>
/// Who may review contributed pages (task A1).
/// Moderators are the accounts whose email is listed under "Moderators" in configuration.
/// For local runs and demos, appsettings.Development.json lists the made-up address
/// moderator@example.test, so any laptop that runs `dotnet run` has a moderator once that
/// address registers. On a real server (Production) that file is not loaded: set the list
/// there with an environment variable (Moderators__0=alex@example.com), never in the repository.
/// The list is the single source of truth: an account removed from it loses the role
/// on the next start.
/// </summary>
public static class ModeratorRoles
{
    public const string Moderator = "Moderator";
    public const string ConfigKey = "Moderators";

    public static IReadOnlySet<string> ConfiguredEmails(IConfiguration configuration) =>
        (configuration.GetSection(ConfigKey).Get<string[]>() ?? [])
            .Select(email => email.Trim())
            .Where(email => email.Length > 0)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

    public static bool IsConfiguredModerator(IConfiguration configuration, string? email) =>
        !string.IsNullOrWhiteSpace(email) && ConfiguredEmails(configuration).Contains(email.Trim());

    /// <summary>
    /// Runs at startup: creates the role if needed, then makes the role match the configured list.
    /// A listed email with no account yet is only logged; it gets the role when it registers.
    /// </summary>
    public static async Task SyncAsync(
        RoleManager<IdentityRole> roleManager,
        UserManager<IdentityUser> userManager,
        IConfiguration configuration,
        ILogger logger)
    {
        if (!await roleManager.RoleExistsAsync(Moderator))
        {
            EnsureSucceeded(await roleManager.CreateAsync(new IdentityRole(Moderator)), $"create the {Moderator} role");
        }

        var configured = ConfiguredEmails(configuration);
        if (configured.Count == 0)
        {
            logger.LogWarning(
                "No moderators are configured, so nobody can open the review queue. Set {Key} (for example the environment variable {Key}__0).",
                ConfigKey, ConfigKey);
        }

        foreach (var current in await userManager.GetUsersInRoleAsync(Moderator))
        {
            if (!configured.Contains(current.Email ?? string.Empty))
            {
                EnsureSucceeded(await userManager.RemoveFromRoleAsync(current, Moderator), $"remove {current.Email} from {Moderator}");
                logger.LogInformation("{Email} is no longer a moderator.", current.Email);
            }
        }

        foreach (var email in configured)
        {
            var user = await userManager.FindByEmailAsync(email);
            if (user is null)
            {
                logger.LogInformation("Moderator {Email} has no account yet; the role is given when it registers.", email);
                continue;
            }

            if (!await userManager.IsInRoleAsync(user, Moderator))
            {
                EnsureSucceeded(await userManager.AddToRoleAsync(user, Moderator), $"make {email} a moderator");
                logger.LogInformation("{Email} is now a moderator.", email);
            }
        }
    }

    public static void EnsureSucceeded(IdentityResult result, string action)
    {
        if (!result.Succeeded)
        {
            var reasons = string.Join("; ", result.Errors.Select(error => error.Description));
            throw new InvalidOperationException($"Could not {action}: {reasons}");
        }
    }
}
