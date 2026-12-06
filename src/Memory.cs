using System;
using System.Runtime.InteropServices;

namespace WhaleGirl
{
    /// <summary>
    /// Keeps the resident set small. A WPF app keeps a lot of reclaimable pages mapped;
    /// after the startup burst settles we drop them so an idle pet costs a few MB instead
    /// of a hundred. Trimming is only ever done while nothing is animating, so it can
    /// never show up as a stutter.
    /// </summary>
    internal static class Memory
    {
        [DllImport("kernel32.dll")]
        private static extern IntPtr GetCurrentProcess();

        [DllImport("kernel32.dll")]
        private static extern bool SetProcessWorkingSetSize(IntPtr process, IntPtr minimum, IntPtr maximum);

        private static DateTime _lastTrim = DateTime.MinValue;

        /// <summary>Collect, then hand the now-unused pages back to the OS.</summary>
        public static void Trim()
        {
            if (DateTime.Now - _lastTrim < TimeSpan.FromSeconds(30))
            {
                return;
            }
            _lastTrim = DateTime.Now;

            try
            {
                GC.Collect(2, GCCollectionMode.Forced, true);
                GC.WaitForPendingFinalizers();
                GC.Collect(2, GCCollectionMode.Forced, true);
            }
            catch (Exception)
            {
                // collection is best effort
            }

            try
            {
                SetProcessWorkingSetSize(GetCurrentProcess(), new IntPtr(-1), new IntPtr(-1));
            }
            catch (Exception)
            {
                // not fatal, the working set just stays where it is
            }
        }
    }
}
