using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

namespace Alethic.Seq.Operator.Shared
{

    /// <summary>
    /// Settings as resolved for sending to Seq: the values, which of them came from Secrets, and a hash of what they were
    /// resolved from.
    /// </summary>
    /// <param name="Values">The value of each setting.</param>
    /// <param name="FromSecrets">The settings whose values came from a Secret.</param>
    /// <param name="Hash">A hash of the settings as the spec gives them and of the versions of the Secrets they were read from.</param>
    public record ResolvedAppSettings(IReadOnlyDictionary<string, string?> Values, IReadOnlySet<string> FromSecrets, string Hash);

    /// <summary>
    /// Compares, hashes and redacts the values of app settings.
    /// </summary>
    /// <remarks>
    /// Seq never returns the value of a sensitive setting, such as a password: it returns <see cref="SeqPreserve"/> in its
    /// place, and keeps the value it has when that is sent back. A changed sensitive value therefore cannot be seen by
    /// reading Seq, so the operator records a hash of what it last sent in <c>status.lastAppliedHash</c> and compares that.
    /// </remarks>
    public static class AppSettingValues
    {

        /// <summary>
        /// What Seq returns in place of the value of a sensitive setting that has one.
        /// </summary>
        public const string SeqPreserve = "[seq-preserve]";

        /// <summary>
        /// What status shows in place of a value that came from a Secret, or that Seq does not return.
        /// </summary>
        public const string Redacted = "<set>";

        /// <summary>
        /// Returns <c>null</c> in place of an empty value, so that an empty value compares the same as no value.
        /// </summary>
        /// <param name="value"></param>
        /// <returns></returns>
        static string? EmptyToNull(string? value) => string.IsNullOrEmpty(value) ? null : value;

        /// <summary>
        /// Returns whether the settings Seq has match the desired settings. An empty value is the same as no value, and a
        /// value Seq does not return matches any desired value but none. Values that are both <c>true</c> or both
        /// <c>false</c> match whatever their case, and a checkbox without a value is <c>false</c>, as Seq stores it.
        /// </summary>
        /// <param name="actual"></param>
        /// <param name="desired"></param>
        /// <param name="checkboxes">The settings the app defines as checkboxes, if known.</param>
        /// <returns></returns>
        public static bool AreEqual(IReadOnlyDictionary<string, string?> actual, IReadOnlyDictionary<string, string?> desired, IReadOnlySet<string>? checkboxes = null)
        {
            foreach (var name in actual.Keys.Union(desired.Keys))
            {
                var a = EmptyToNull(actual.GetValueOrDefault(name));
                var d = EmptyToNull(desired.GetValueOrDefault(name));

                if (checkboxes is not null && checkboxes.Contains(name))
                {
                    a ??= bool.FalseString;
                    d ??= bool.FalseString;
                }

                if (a == SeqPreserve)
                {
                    if (d is null)
                        return false;

                    continue;
                }

                if (a == d)
                    continue;

                if (bool.TryParse(a, out var ab) && bool.TryParse(d, out var db) && ab == db)
                    continue;

                return false;
            }

            return true;
        }

        /// <summary>
        /// Hashes lines of text, in the order given.
        /// </summary>
        /// <param name="lines"></param>
        /// <returns></returns>
        public static string Hash(IEnumerable<string> lines)
        {
            return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(string.Join("\n", lines))));
        }

        /// <summary>
        /// Returns the settings Seq has as status shows them: without empty values, and with values that came from a
        /// Secret, or that Seq does not return, replaced by <see cref="Redacted"/>.
        /// </summary>
        /// <param name="actual"></param>
        /// <param name="fromSecrets">The settings the spec reads from a Secret.</param>
        /// <returns></returns>
        public static Dictionary<string, string?> Redact(IReadOnlyDictionary<string, string?>? actual, IReadOnlySet<string> fromSecrets)
        {
            var result = new Dictionary<string, string?>();

            foreach (var (name, value) in actual ?? new Dictionary<string, string?>())
                if (string.IsNullOrEmpty(value) == false)
                    result[name] = value == SeqPreserve || fromSecrets.Contains(name) ? Redacted : value;

            return result;
        }

        /// <summary>
        /// Returns the names of the settings in <paramref name="settings"/> read from a Secret.
        /// </summary>
        /// <param name="settings"></param>
        /// <returns></returns>
        public static HashSet<string> FromSecrets(IEnumerable<AppSetting>? settings)
        {
            return (settings ?? []).Where(i => i?.ValueFrom is not null && i.Name is not null).Select(i => i.Name!).ToHashSet();
        }

    }

}
