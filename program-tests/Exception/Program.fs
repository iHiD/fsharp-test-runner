let first (steps: int list) =
    List.item 3 steps

let count steps =
    first steps + 1

Maze.move ()
printfn "%d" (count [ 1; 2 ])
