namespace Flap

open System.Threading.Tasks

/// Blocking a thread on a `Task`, which Fable cannot do. Dispatch asks here instead of using `#if`.
module internal Blocking =

    /// Whether a thread may wait for a `Task` result (.NET), or not (Fable).
    let canBlock: bool =
#if FABLE_COMPILER
        false
#else
        true
#endif

    /// Wait for the result. Only call it when `canBlock`.
    let await (t: Task<int>) : int =
#if FABLE_COMPILER
        failwith "cannot block on a Task under Fable"
#else
        t.GetAwaiter().GetResult()
#endif
