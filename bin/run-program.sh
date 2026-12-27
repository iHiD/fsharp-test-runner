#!/usr/bin/env sh

# Synopsis:
# Run the program that bin/build-program.sh built in a folder, once.

# Arguments:
# $1: path to the folder that holds the built program

# Environment:
# INTEROP_CALLS and INTEROP_REPLIES: the paths of two named pipes, set by the caller.
# The program's library sends each call on the first pipe and reads the reply from the second.

# Output:
# The program's own output and exit code.

# Example:
# ./bin/run-program.sh path/to/program/folder/

if [ "$#" -lt 1 ]; then
    echo "usage: ./bin/run-program.sh path/to/program/folder/" >&2
    exit 1
fi

# The program inherits this open end of the calls pipe, so a caller that reads
# the pipe until it closes also reads the program's calls.
if [ -n "${INTEROP_CALLS:-}" ]; then
    exec 9> "${INTEROP_CALLS}"
    printf '@launched\ttests.results_per_test\ttests.task_ids\tprograms.stdout\tprograms.stdout_per_line\n' >&9
fi

input_dir=$(realpath "${1%/}")

project_file=$(find "${input_dir}" -maxdepth 1 -name '*.fsproj' | head -n 1)
project_name=$(basename "${project_file}" .fsproj)
program="${input_dir}/.build/bin/${project_name}/debug/${project_name}.dll"

# The runtime calls this hook before the program starts. It sends each print with its line
# (see docs/programs/stdout_per_line.md).
export DOTNET_STARTUP_HOOKS=/opt/test-runner/stdout-per-line/StdoutPerLine.dll

if [ ! -f "${program}" ]; then
    echo "No built program found in ${input_dir}. Run bin/build-program.sh first." >&2
    exit 1
fi

cd "${input_dir}" || exit 1
exec dotnet "${program}"
