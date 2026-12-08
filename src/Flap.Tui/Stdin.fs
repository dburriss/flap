namespace Flap.Tui

#if !FABLE_COMPILER

open System.Collections.Concurrent
open System.IO
open System.Threading
open Microsoft.Win32.SafeHandles

/// The real standard input, as an `InputSource`. .NET only.
[<RequireQualifiedAccess>]
module Stdin =

    /// Reads fd 0 itself. Not `Console.In` or `Console.OpenStandardInput()`: on a terminal those are line readers
    /// that only deliver bytes after Enter, whatever the terminal mode is.
    ///
    /// A background thread does the blocking read and queues what it gets, so `Read` can time out. Make one source
    /// per process: each has its own reader thread, and a thread blocked in a read cannot be cancelled, so it
    /// outlives the program's use of it (it is a background thread and does not keep the process alive) and may
    /// take a key press that nobody will read.
    let source () : InputSource =
        let queue = new BlockingCollection<ReadResult>()

        let reader () =
            try
                use stream = new FileStream(new SafeFileHandle(nativeint 0, false), FileAccess.Read, 1, false)
                let buffer: byte[] = Array.zeroCreate 1024
                let mutable go = true

                while go do
                    let n = stream.Read(buffer, 0, buffer.Length)

                    if n <= 0 then
                        go <- false
                    else
                        queue.Add(ReadResult.Data(Array.sub buffer 0 n))
            with _ ->
                ()

            queue.Add ReadResult.EndOfInput

        let thread = Thread(reader, IsBackground = true)
        thread.Start()
        let ended = ref false

        { Read =
            fun timeoutMs ->
                if ended.Value then
                    ReadResult.EndOfInput
                else
                    // TryTake leaves `item` null when it times out, so never return it in that case
                    let mutable item = Unchecked.defaultof<ReadResult>

                    if queue.TryTake(&item, timeoutMs) then
                        match item with
                        | ReadResult.EndOfInput ->
                            ended.Value <- true
                            item
                        | _ -> item
                    else
                        ReadResult.TimedOut }
#endif
