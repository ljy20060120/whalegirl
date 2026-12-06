using System;
using System.IO;

namespace WhaleGirl
{
    /// <summary>
    /// Where assets/config/holidays live. The window can override it (the render harness
    /// points at a project folder); the data layer only needs this, not the UI type.
    /// </summary>
    internal static class AppPaths
    {
        internal static string Root = string.Empty;

        internal static string Directory
        {
            get
            {
                return Root.Length > 0
                    ? Root
                    : Path.GetDirectoryName(typeof(AppPaths).Assembly.Location);
            }
        }
    }
}
