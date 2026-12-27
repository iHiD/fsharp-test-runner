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

`bin/build-program.sh` and `bin/run-program.sh` each start by sending one line on the calls pipe, which names the runner's features: `@launched`, then `tests.results_per_test`, `tests.task_ids`, `programs.stdout` and `programs.stdout_per_line`, separated by tabs.

With `programs.stdout_per_line`, the program sends an event for each print, with the line of `Program.fs` that printed it.
[docs/programs/stdout_per_line.md](docs/programs/stdout_per_line.md) describes the events.

`./bin/run-program-tests.sh` builds and runs the program in `program-tests/` with a stand-in for the caller, and `./bin/run-tests-in-docker.sh` runs it in the image.

### Scripts

The scripts in this repository are written in PowerShell. As PowerShell is cross-platform nowadays, you can also install it on [Linux](https://docs.microsoft.com/en-us/powershell/scripting/install/installing-powershell-core-on-linux?view=powershell-6) and [macOS](https://docs.microsoft.com/en-us/powershell/scripting/install/installing-powershell-core-on-macos?view=powershell-6).

[test-runner-interface]: https://exercism.org/docs/building/tooling/test-runners/interface
