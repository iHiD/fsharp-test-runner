let step () =
    Maze.move ()
    printfn "moved"

printfn "Starting"
step ()
printf "a\t"; printfn "b\\c"
printf "%d moves" 3
