namespace Blasphemous.Framework.Stats.ItemExtensions
{
    /// <summary>
    /// The immutable result of checking whether the optional C# extension integration can run.
    /// </summary>
    internal sealed class ItemExtensionAvailability
    {
        private ItemExtensionAvailability(bool isAvailable, string diagnostic)
        {
            IsAvailable = isAvailable;
            Diagnostic = diagnostic;
        }

        internal bool IsAvailable { get; private set; }

        /// <summary>
        /// Null when available; otherwise an actionable explanation for the player or mod author.
        /// </summary>
        internal string Diagnostic { get; private set; }

        internal static ItemExtensionAvailability Available()
        {
            return new ItemExtensionAvailability(true, null);
        }

        internal static ItemExtensionAvailability Unavailable(string diagnostic)
        {
            return new ItemExtensionAvailability(false, diagnostic);
        }
    }
}
