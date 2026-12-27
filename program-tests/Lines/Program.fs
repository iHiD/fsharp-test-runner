open Maze

type Robot = { Name: string; Steps: int }

let walk robot distance =
    for _ in 1..distance do
        move ()

    { robot with Steps = robot.Steps + distance }

let mutable robot = { Name = "Robbie"; Steps = 0 }
let turns = ResizeArray<string>()

while robot.Steps < 3 do
    robot <- walk robot 2
    turnLeft ()
    turns.Add "left"

let doubled = [ 1; 2 ] |> List.map (fun n -> n * 2)
let total = List.sum doubled
let label = "tab\there"
printfn "%s took %d steps and %d turns, and the total is %d" robot.Name robot.Steps turns.Count total
