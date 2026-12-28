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

`bin/build-program.sh` and `bin/run-program.sh` each start by sending one line on the calls pipe, which names the runner's features: `@launched`, then `tests.results_per_test`, `tests.task_ids`, `programs.stdout` and `programs.executed_lines`, separated by tabs.
An event is one line of fields with a tab between them, and the first field is `@` and the event's name.
An event gets no reply.
Inside a field, a tab is written `\t`, a new line `\n`, a carriage return `\r` and a backslash `\\`.

```
@launched	tests.results_per_test	tests.task_ids	programs.stdout	programs.executed_lines
```

### Reporting each line (`executed_lines`)

While the program runs, it sends the caller these events about the student's file.
The file is the last source file in the project, which is the file an F# program starts in.

```
@line_started	12
@variable_changed	12	count	1
```

- `@line_started` and a line number says that the line is about to run.
- `@variable_changed` has the line that made the change, the variable's name, and its value as text of at most 100 characters.
  There is one event for each variable.
- The changes a line made are sent before the next `@line_started` of the same function call, or before the function returns.
  So when a line sets a variable from a function's result, the change arrives after the function's lines, and names the line that called it.
- A function's parameters are sent straight after the `@line_started` of its first line, and name that line.
- After 10,000 `@line_started` events the program sends `@lines_stopped` with the line, and carries on without reporting.

.NET has no hook that reports each line, so `build-program.sh` rewrites the compiled program.
`src/LineTrace.targets` adds a step to the build, straight after the compiler.
In that step, `src/LineTrace.Rewriter` opens the compiled program and its debug information with Mono.Cecil, and inserts a call at each place where a line of the student's file begins.
The calls go to `src/LineTrace.Runtime`, a small library that the build adds to the program, which keeps track of the variables and writes the events.
The image holds both, built, in `/opt/test-runner/line-trace`.

`./bin/run-program-tests.sh` builds and runs each program in `program-tests/` with a stand-in for the caller, and `./bin/run-tests-in-docker.sh` runs it in the image.

### Scripts

The scripts in this repository are written in PowerShell. As PowerShell is cross-platform nowadays, you can also install it on [Linux](https://docs.microsoft.com/en-us/powershell/scripting/install/installing-powershell-core-on-linux?view=powershell-6) and [macOS](https://docs.microsoft.com/en-us/powershell/scripting/install/installing-powershell-core-on-macos?view=powershell-6).

[test-runner-interface]: https://exercism.org/docs/building/tooling/test-runners/interface
