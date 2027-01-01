using System.IO;
using System.Runtime.InteropServices;

namespace Remy;

/// <summary>
/// Moves a file to the Recycle Bin, or fails. The usual ways to delete remove a file for good, without a word,
/// when it does not fit in the bin or the drive has none. Needs a thread in STA mode.
/// </summary>
static class RecycleBin
{
    public static void Take(string file)
    {
        var work = (IFileOperation)Activator.CreateInstance(Type.GetTypeFromCLSID(new("3ad05575-8857-4850-9277-11b85bdb8e09"))!)!;
        // No questions or messages from Windows, and always to the bin.
        work.SetOperationFlags(Silent | NoConfirmation | NoErrorBox | RecycleOnDelete);
        SHCreateItemFromParsingName(file, 0, typeof(IShellItem).GUID, out var item);
        var watch = new OnlyToTheBin();
        work.DeleteItem(item, watch);
        int result = work.PerformOperations();
        if (watch.Refused) throw new AssistantException("Windows can't put this file in the Recycle Bin, so I did not delete it.");
        Marshal.ThrowExceptionForHR(result);
        work.GetAnyOperationsAborted(out bool stopped);
        if (stopped || File.Exists(file)) throw new IOException("Windows did not move the file. It may be in use.");
    }

    sealed class OnlyToTheBin : IFileOperationProgressSink
    {
        public bool Refused { get; private set; }

        // Windows leaves this flag out when the file would be gone for good.
        public int PreDeleteItem(uint flags, nint item)
        {
            Refused = (flags & RecycleIfPossible) == 0;
            return Refused ? Abort : 0;
        }

        public void StartOperations() { }
        public void FinishOperations(int result) { }
        public void PreRenameItem(uint flags, nint item, nint name) { }
        public void PostRenameItem(uint flags, nint item, nint name, int result, nint made) { }
        public void PreMoveItem(uint flags, nint item, nint folder, nint name) { }
        public void PostMoveItem(uint flags, nint item, nint folder, nint name, int result, nint made) { }
        public void PreCopyItem(uint flags, nint item, nint folder, nint name) { }
        public void PostCopyItem(uint flags, nint item, nint folder, nint name, int result, nint made) { }
        public void PostDeleteItem(uint flags, nint item, int result, nint made) { }
        public void PreNewItem(uint flags, nint folder, nint name) { }
        public void PostNewItem(uint flags, nint folder, nint name, nint template, uint attributes, int result, nint made) { }
        public void UpdateProgress(uint total, uint done) { }
        public void ResetTimer() { }
        public void PauseTimer() { }
        public void ResumeTimer() { }
    }

    const uint Silent = 0x4, NoConfirmation = 0x10, NoErrorBox = 0x400, RecycleOnDelete = 0x80000, RecycleIfPossible = 0x80;
    const int Abort = unchecked((int)0x80004004);

    [DllImport("shell32.dll", CharSet = CharSet.Unicode, PreserveSig = false)]
    static extern void SHCreateItemFromParsingName(string path, nint context, in Guid type, out IShellItem item);

    // Windows finds these methods by their order, so the unused ones must stay.
    [ComImport, Guid("43826d1e-e718-42ee-bc55-a1e261c37bfe"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IShellItem;

    [ComImport, Guid("947aab5f-0a5c-4c13-b4d6-4bf7836fc9f8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IFileOperation
    {
        void Advise(); void Unadvise();
        void SetOperationFlags(uint flags);
        void SetProgressMessage(); void SetProgressDialog(); void SetProperties(); void SetOwnerWindow(); void ApplyPropertiesToItem(); void ApplyPropertiesToItems();
        void RenameItem(); void RenameItems(); void MoveItem(); void MoveItems(); void CopyItem(); void CopyItems();
        void DeleteItem(IShellItem item, IFileOperationProgressSink watch);
        void DeleteItems(); void NewItem();
        [PreserveSig] int PerformOperations();
        void GetAnyOperationsAborted([MarshalAs(UnmanagedType.Bool)] out bool stopped);
    }

    [ComImport, Guid("04b0f1a7-9490-44bc-96e1-4296a31252e2"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IFileOperationProgressSink
    {
        void StartOperations();
        void FinishOperations(int result);
        void PreRenameItem(uint flags, nint item, nint name);
        void PostRenameItem(uint flags, nint item, nint name, int result, nint made);
        void PreMoveItem(uint flags, nint item, nint folder, nint name);
        void PostMoveItem(uint flags, nint item, nint folder, nint name, int result, nint made);
        void PreCopyItem(uint flags, nint item, nint folder, nint name);
        void PostCopyItem(uint flags, nint item, nint folder, nint name, int result, nint made);
        [PreserveSig] int PreDeleteItem(uint flags, nint item);
        void PostDeleteItem(uint flags, nint item, int result, nint made);
        void PreNewItem(uint flags, nint folder, nint name);
        void PostNewItem(uint flags, nint folder, nint name, nint template, uint attributes, int result, nint made);
        void UpdateProgress(uint total, uint done);
        void ResetTimer();
        void PauseTimer();
        void ResumeTimer();
    }
}
