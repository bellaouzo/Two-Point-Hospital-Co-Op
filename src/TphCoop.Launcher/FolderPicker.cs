using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

namespace TphCoop.Launcher;

/// <summary>The normal Windows window for choosing a folder. This version of .NET only brings an old one.</summary>
internal static class FolderPicker
{
    private const int PickFolders = 0x20, FileSystemOnly = 0x40, PathMustExist = 0x800;
    private const int FileSystemPath = unchecked((int)0x80058000);

    /// <summary>Returns null when the player cancels.</summary>
    public static string? Pick(Window owner, string title)
    {
        var dialog = (IFileOpenDialog)new FileOpenDialog();
        try
        {
            dialog.GetOptions(out var options);
            dialog.SetOptions(options | PickFolders | FileSystemOnly | PathMustExist);
            dialog.SetTitle(title);
            if (dialog.Show(new WindowInteropHelper(owner).Handle) != 0)
            {
                return null;
            }

            dialog.GetResult(out var item);
            item.GetDisplayName(FileSystemPath, out var path);
            return path;
        }
        finally
        {
            Marshal.FinalReleaseComObject(dialog);
        }
    }

    [ComImport]
    [Guid("DC1C5A9C-E88A-4dde-A5A1-60F82A20AEF7")]
    private class FileOpenDialog
    {
    }

    // Only the methods that are used have their real parameters. The order is what counts.
    [ComImport]
    [Guid("d57c7288-d4ad-4768-be02-9d969532d960")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IFileOpenDialog
    {
        [PreserveSig]
        int Show(IntPtr owner);

        void SetFileTypes();

        void SetFileTypeIndex();

        void GetFileTypeIndex();

        void Advise();

        void Unadvise();

        void SetOptions(int options);

        void GetOptions(out int options);

        void SetDefaultFolder();

        void SetFolder();

        void GetFolder();

        void GetCurrentSelection();

        void SetFileName();

        void GetFileName();

        void SetTitle([MarshalAs(UnmanagedType.LPWStr)] string title);

        void SetOkButtonLabel();

        void SetFileNameLabel();

        void GetResult(out IShellItem item);
    }

    [ComImport]
    [Guid("43826D1E-E718-42EE-BC55-A1E261C37BFE")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IShellItem
    {
        void BindToHandler();

        void GetParent();

        void GetDisplayName(int kind, [MarshalAs(UnmanagedType.LPWStr)] out string name);
    }
}
