using System.Text.RegularExpressions;
using Discord;
using Discord.Interactions;

namespace LiveBot.Discord.SlashCommands.Helpers
{
    public class UriConverter : TypeConverter<Uri>
    {
        public override ApplicationCommandOptionType GetDiscordType() => ApplicationCommandOptionType.String;

        public override Task<TypeConverterResult> ReadAsync(IInteractionContext context, IApplicationCommandInteractionDataOption option, IServiceProvider services)
        {
            if (Uri.TryCreate(option.Value as string, UriKind.Absolute, out var uri))
                return Task.FromResult(TypeConverterResult.FromSuccess(uri));

            return Task.FromResult(TypeConverterResult.FromError(
                InteractionCommandError.ConvertFailed,
                "Could not convert your input to a proper URL. Enter the full address, for example https://twitch.tv/bsquidwrd"
            ));
        }
    }

    public static class UriUtils
    {
        public static Uri? FindFirstUri(string input)
        {
            const string URLPattern = "(ht|f)tp(s?)\\:\\/\\/[0-9a-zA-Z]([-.\\w]*[0-9a-zA-Z])*(:(0-9)*)*(\\/?)([a-zA-Z0-9\\-\\.\\?\\,\'\\/\\\\\\+&%\\$#_]*)?";
            var URLRegex = new Regex(URLPattern, RegexOptions.IgnoreCase | RegexOptions.Compiled);

            if (Regex.IsMatch(input, URLPattern))
            {
                var URLMatch = URLRegex.Match(input);
                var firstURL = URLMatch.Groups[0].ToString();
                return new Uri(firstURL);
            }
            else
            {
                return null;
            }
        }
    }
}