#!/usr/bin/env sh

# Synopsis:
# Run the program that bin/build-program.sh built in a folder, once.

# Arguments:
# $1: path to the folder that holds the built program

# Environment:
# INTEROP_CALLS and INTEROP_REPLIES: the paths of two named pipes, set by the caller.
# The program's library sends each call on the first pipe and reads the reply from the second.

# Output:
# The program's own output, error output and exit code.
# The script and the program also send events to the caller on the calls pipe. The first is
# "launched", which lists the runner's features. The program then sends "line_started" before each
# line of the student's file that it runs, and "variable_changed" for each variable a line changed.
# If the program stops with an exception that nothing caught, the script also sends an error_raised event
# to the caller, then an error_frame_added event for each place in Program.fs that was running.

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
    printf '@launched\ttests.results_per_test\ttests.task_ids\tprograms.stdout\tprograms.executed_lines\tprograms.structured_errors\tprograms.stdout_per_line\n' >&9
fi

runner_dir=$(cd "$(dirname "$0")/.." && pwd)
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
# The program's error output goes through a file, so an exception that nothing caught can be read from it.
# Only the end of a long error output is kept. When the caller stops the program with TERM,
# this script and the tail outlive it, so what the program wrote still reaches the error output.
error_output=$(mktemp)
exit_code_file=$(mktemp)
trap true TERM
{
    { dotnet "${program}"; echo $? > "${exit_code_file}"; } 2>&1 1>&3 3>&- |
        (trap '' TERM; exec tail -c 1048576 > "${error_output}")
} 3>&1
exit_code=$(cat "${exit_code_file}")
cat "${error_output}" >&2

if [ -n "${exit_code}" ] && [ "${exit_code}" -ne 0 ] && [ -n "${INTEROP_CALLS:-}" ]; then
    # The stack trace names each file by its full path, which the caller doesn't need.
    sed "s|$(pwd -P)/||g" "${error_output}" | awk -v mode=runtime -v entry=Program.fs -f "${runner_dir}/bin/program_errors.awk" >&9
fi
rm "${error_output}" "${exit_code_file}"
exit "${exit_code:-143}"
