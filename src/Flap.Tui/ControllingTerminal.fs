namespace Flap.Tui

#if !FABLE_COMPILER

open System
open System.IO
open System.Runtime.InteropServices

/// The controlling terminal (`/dev/tty`) as a key source, for a program whose stdin carries data: in
/// `cat app.log | viewer` the text is on stdin and the keys come from the person at the terminal. .NET only, Unix
/// only (macOS, Linux).
///
/// The source waits with `select` (with a timeout, so the decoder's Escape timeout works) and then reads what
/// arrived. Raw mode is `RawMode.enterOn` on its descriptor. `Host.controlling` runs a program on it.
[<RequireQualifiedAccess>]
module ControllingTerminal =

    module private Native =
        // `select`, not `poll`: macOS's `poll` does not work on terminal devices (it reports POLLNVAL). The sets and
        // the timeout are byte buffers (see `source`); a null timeout waits for as long as it takes.
        [<DllImport("libc", EntryPoint = "select", SetLastError = true)>]
        extern int select(int nfds, byte[] readfds, nativeint writefds, nativeint errorfds, byte[] timeout)

    // An fd_set is 1024 bits on macOS and Linux, and on little-endian machines bit n is bit n % 8 of byte n / 8 on
    // both (their words are 32 and 64 bits). A timeval is 16 bytes on both 64-bit platforms: seconds as 64 bits,
    // then microseconds (32 bits on macOS, 64 on Linux; the high half is zero either way).
    let private fdSetSize = 128

    // `fd` as a byte source: `select` waits up to the timeout, then one `read` takes what arrived.
    let private source (stream: FileStream) (fd: int) : InputSource =
        let buffer: byte[] = Array.zeroCreate 1024

        let rec read (timeoutMs: int) : ReadResult =
            let set: byte[] = Array.zeroCreate fdSetSize
            set.[fd / 8] <- byte (1 <<< (fd % 8))

            let timeval =
                if timeoutMs < 0 then
                    null
                else
                    let t: byte[] = Array.zeroCreate 16
                    BitConverter.GetBytes(int64 (timeoutMs / 1000)).CopyTo(t, 0)
                    BitConverter.GetBytes(int32 ((timeoutMs % 1000) * 1000)).CopyTo(t, 8)
                    t

            let n = Native.select (fd + 1, set, 0n, 0n, timeval)

            if n = 0 then
                ReadResult.TimedOut
            elif n < 0 then
                // EINTR (4 on macOS and Linux): a signal, such as a resize, arrived while waiting
#if NET6_0_OR_GREATER
                let error = Marshal.GetLastPInvokeError()
#else
                let error = Marshal.GetLastWin32Error()
#endif
                if error = 4 then read timeoutMs else ReadResult.EndOfInput
            else
                let got = stream.Read(buffer, 0, buffer.Length)
                if got <= 0 then ReadResult.EndOfInput else ReadResult.Data(Array.sub buffer 0 got)

        { Read = read }

    /// The controlling terminal opened for reading keys: its bytes as an `InputSource`, and the function that puts
    /// it in raw mode (`RawMode.enterOn` its descriptor). `None` when the process has none (`setsid`, a daemon, most
    /// CI) or on Windows. The descriptor stays open for the life of the process; open it once.
    let open' () : (InputSource * (unit -> Result<unit -> unit, string>)) option =
        if RuntimeInformation.IsOSPlatform OSPlatform.Windows || not BitConverter.IsLittleEndian then
            None
        else
            try
                let stream = new FileStream("/dev/tty", FileMode.Open, FileAccess.Read, FileShare.ReadWrite, 1, false)
                let fd = int (stream.SafeFileHandle.DangerousGetHandle())

                if fd >= fdSetSize * 8 then
                    stream.Dispose()
                    None
                else
                    Some(source stream fd, (fun () -> RawMode.enterOn fd))
            with _ ->
                None
#endif
