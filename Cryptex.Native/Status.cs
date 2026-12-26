namespace Cryptex.Native;

/// <summary>What every exported function returns. The numbers are those of cryptex.h.</summary>
public enum Status
{
    Ok = 0,
    InvalidHandle = 1,
    Busy = 2,
    InvalidArgument = 3,
    BufferTooSmall = 4,
    NoScript = 5,
    LoadFailed = 6,
    AttachFailed = 7,
    RunFailed = 8,
    NotRunning = 9,
    WrongKind = 10,
    OutOfRange = 11,
    InternalError = 12
}
