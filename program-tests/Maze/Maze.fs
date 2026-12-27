[<RequireQualifiedAccess>]
module Maze

let move () = Interop.exec "move" [] |> ignore

let turnLeft () = Interop.exec "turn_left" [] |> ignore

let canMove () = Interop.exec "can_move" [] = "true"
