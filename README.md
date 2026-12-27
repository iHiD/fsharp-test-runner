# Exercism F# test runner

A test runner automatically verifies if a submission passes all the tests.

This repository contains the F# test runner, which implements the [test runner interface][test-runner-interface].

## Running the tests

To run a solution's tests, follow these steps:

1. Open a command prompt in the root directory.
1. Run `./bin/run.sh <exercise> <input-directory> <output-directory>`. This script will:
   1. Make sure all tests run (no skipped tests) for the solution found in `<input-directory>`.
   1. Run all the tests.
   1. Once the script has completed, the test results will be written to `<output-directory>/results.json`.

## Running the tests using Docker

To run a solution's tests using a Docker container, follow these steps:

1. Open a command prompt in the root directory.
1. Run `./bin/run-in-docker.sh <exercise> <input-directory> <output-directory>`. This script will:
   1. Make sure all tests run (no skipped tests) for the solution found in `<input-directory>`.
   1. Run all the tests.
   1. Once the script has completed, the test results will be written to `<output-directory>/results.json`.

## Running a program

`./bin/build-program.sh <input-directory>` builds the F# program in `<input-directory>` once, and leaves it in the folder's `.build` folder.
The folder holds a project file and the program's source files.
If the program doesn't build, the compiler's errors go to standard error and the exit code is the build's.

`./bin/run-program.sh <input-directory>` runs the built program once.
The script is for a caller on the other end of two named pipes.
The caller sets `INTEROP_CALLS` and `INTEROP_REPLIES` to the pipes' paths, and the program's library sends each call on the first pipe and reads the reply from the second.
The program's output and exit code are its own.

Before the program starts, `run-program.sh` sends the caller one event on the calls pipe, `@launched`, with the features this runner has.
An event is one line: `@`, a type, a tab, a line number of the student's file, a tab and a JSON object.
An event gets no reply.

### Reporting each line (`executed_lines`)

While the program runs, it sends the caller a `@line` event before each line of the student's file.
The file is the last source file in the project, which is the file an F# program starts in.

```
@line	12	{"depth":1,"variables":{"count":"1"}}
```

- `depth` is the number of the student's functions and closures that are running.
- `variables` holds the values changed since the last line of the same function call, each as text of at most 100 characters.
  The key is left out when nothing changed.
- When a function ends, a `@variables` event carries what its last line changed.
- After 10,000 line events the program sends `@lines_stopped` and carries on without reporting.

.NET has no hook that reports each line, so `build-program.sh` rewrites the compiled program.
`src/LineTrace.targets` adds a step to the build, straight after the compiler.
In that step, `src/LineTrace.Rewriter` opens the compiled program and its debug information with Mono.Cecil, and inserts a call at each place where a line of the student's file begins.
The calls go to `src/LineTrace.Runtime`, a small library that the build adds to the program, which keeps track of the variables and writes the events.
The image holds both, built, in `/opt/test-runner/line-trace`.

`./bin/run-program-tests.sh` builds and runs each program in `program-tests/` with a stand-in for the caller, and `./bin/run-tests-in-docker.sh` runs it in the image.

### Scripts

The scripts in this repository are written in PowerShell. As PowerShell is cross-platform nowadays, you can also install it on [Linux](https://docs.microsoft.com/en-us/powershell/scripting/install/installing-powershell-core-on-linux?view=powershell-6) and [macOS](https://docs.microsoft.com/en-us/powershell/scripting/install/installing-powershell-core-on-macos?view=powershell-6).

[test-runner-interface]: https://exercism.org/docs/building/tooling/test-runners/interface
