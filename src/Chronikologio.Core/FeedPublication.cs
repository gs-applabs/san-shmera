namespace Chronikologio.Core;

public enum FeedWriteResult { Written, Unchanged, Busy, Unavailable }

/// <summary>Cooperative, per-folder publisher ownership. An open exclusive lock file is the lease;
/// the empty file is never deleted, so process exit releases ownership without a stale lock.
/// All updated publishers (including one-shot FeedExchange.TryWrite callers) use this gate;
/// older binaries cannot be forced to honor it.</summary>
public sealed class FeedPublication : IDisposable
{
    private readonly object _gate=new();
    private readonly string _folder;
    private FileStream? _lease;
    private bool _disposed;
    public FeedPublication(string? folder=null)=>_folder=folder??FeedExchange.DefaultFolder;
    public bool HasOwnership { get { lock(_gate)return _lease is not null; } }
    public FeedWriteResult Publish(DayStore store,DateOnly? day=null)
    {
        lock(_gate)
        {
            if(_disposed)return FeedWriteResult.Unavailable;
            if(_lease is null)
            {
                try
                {
                    Directory.CreateDirectory(_folder);
                    var path=Path.Combine(_folder,FeedExchange.FileName+".lock");
                    if(File.Exists(path)&&(File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0)return FeedWriteResult.Unavailable;
                    _lease=new FileStream(path,FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None);
                }
                catch(IOException){return FeedWriteResult.Busy;}
                catch(Exception ex) when(ex is UnauthorizedAccessException or ArgumentException or NotSupportedException){return FeedWriteResult.Unavailable;}
            }
            return FeedExchange.Write(store,day,_folder);
        }
    }
    public void Dispose()
    {
        lock(_gate){if(_disposed)return;_disposed=true;_lease?.Dispose();_lease=null;}
    }
}
