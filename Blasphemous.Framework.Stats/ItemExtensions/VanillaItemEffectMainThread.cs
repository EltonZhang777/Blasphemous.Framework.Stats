using System.Threading;

namespace Blasphemous.Framework.Stats.ItemExtensions
{
    /// <summary>
    /// Records the Unity main thread when Stats starts. Vanilla effect factories are only called
    /// on this thread; an uncaptured process rejects registration rather than guessing a thread.
    /// </summary>
    internal static class VanillaItemEffectMainThread
    {
        private const int Uncaptured = -1;
        private static int _threadId = Uncaptured;

        internal static int CurrentThreadId
        {
            get { return Interlocked.CompareExchange(ref _threadId, 0, 0); }
        }

        internal static void CaptureCurrentThread()
        {
            Interlocked.CompareExchange(ref _threadId, Thread.CurrentThread.ManagedThreadId, Uncaptured);
        }
    }
}
