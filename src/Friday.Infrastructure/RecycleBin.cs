using System.Runtime.InteropServices;

namespace Friday.Infrastructure;

/// <summary>Dosyayı kalıcı silmeden Geri Dönüşüm Kutusu'na gönderir (Windows kabuğunun geri alınabilir silmesi).</summary>
public static partial class RecycleBin
{
    private const uint FoDelete = 3;
    private const ushort FofSilent = 0x0004;
    private const ushort FofNoConfirmation = 0x0010;
    private const ushort FofAllowUndo = 0x0040;
    private const ushort FofNoErrorUi = 0x0400;

    /// <summary>Gönderildiyse true.</summary>
    public static unsafe bool Send(string path)
    {
        if (!File.Exists(path))
        {
            return false;
        }

        var from = Path.GetFullPath(path) + "\0\0";
        fixed (char* source = from)
        {
            var operation = new FileOperation
            {
                Function = FoDelete,
                From = source,
                Flags = FofAllowUndo | FofNoConfirmation | FofSilent | FofNoErrorUi
            };
            return SHFileOperation(&operation) == 0 && operation.Aborted == 0;
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private unsafe struct FileOperation
    {
        public nint Window;
        public uint Function;
        public char* From;
        public char* To;
        public ushort Flags;
        public int Aborted;
        public nint Mappings;
        public char* Title;
    }

    [LibraryImport("shell32.dll", EntryPoint = "SHFileOperationW")]
    private static unsafe partial int SHFileOperation(FileOperation* operation);
}
