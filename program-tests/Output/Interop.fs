module Interop

open System
open System.Diagnostics
open System.IO

let private calls = new StreamWriter(Environment.GetEnvironmentVariable "INTEROP_CALLS", AutoFlush = true)
let private replies = new StreamReader(Environment.GetEnvironmentVariable "INTEROP_REPLIES")

let private callerLine () =
    StackTrace(true).GetFrames()
    |> Array.tryFind (fun frame -> not (isNull (frame.GetFileName())) && frame.GetFileName().EndsWith "Program.fs")
    |> Option.map (fun frame -> frame.GetFileLineNumber())
    |> Option.defaultValue 0

// A tab or a new line inside a field would end the field or the line.
let private escape (field: string) =
    field.Replace("\\", "\\\\").Replace("\t", "\\t").Replace("\n", "\\n").Replace("\r", "\\r")

let private unescape (field: string) =
    Text.RegularExpressions.Regex.Replace(field, @"\\(.)", fun found ->
        match found.Groups.[1].Value with
        | "t" -> "\t"
        | "n" -> "\n"
        | "r" -> "\r"
        | other -> other)

let private send (name: string) (line: int) (args: string list) =
    calls.WriteLine(String.Join("\t", name :: string line :: List.map escape args))

    let reply = (replies.ReadLine() |> Option.ofObj |> Option.defaultValue "").Split('\t', 2)
    if reply.[0] <> "ok" then exit 1
    if reply.Length > 1 then unescape reply.[1] else ""

send "program_started" 0 [] |> ignore

let exec (name: string) (args: string list) = send name (callerLine ()) args
