// The student's program references this assembly, and opens this module in every file.
// F# writes one printf in several pieces, so these take the place of printf and printfn
// and write the whole text at once. The startup hook then sends it as one event.
namespace StdoutPerLine

[<AutoOpen>]
module Print =
    let printf format = Printf.kprintf (fun (text: string) -> System.Console.Out.Write text) format
    let printfn format = Printf.kprintf (fun (text: string) -> System.Console.Out.WriteLine text) format

[<assembly: AutoOpen("StdoutPerLine")>]
do ()
