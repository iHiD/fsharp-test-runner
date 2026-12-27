#!/usr/bin/env sh

# Synopsis:
# Build the program in a folder once, so that bin/run-program.sh can run it any number of times.

# Arguments:
# $1: path to the folder that holds the program's project file and source files

# Output:
# Nothing if the program builds. The built program is left in the folder's .build folder.
# If the program doesn't build, the compiler's errors go to standard error and the exit code
# is the build's.

# Example:
# ./bin/build-program.sh path/to/program/folder/

if [ "$#" -lt 1 ]; then
    echo "usage: ./bin/build-program.sh path/to/program/folder/" >&2
    exit 1
fi

if [ -n "${INTEROP_CALLS:-}" ]; then
    printf '@launched\ttests.results_per_test\ttests.task_ids\tprograms.stdout\tprograms.stdout_per_line\n' > "${INTEROP_CALLS}"
fi

input_dir=$(realpath "${1%/}")

project_file=$(find "${input_dir}" -maxdepth 1 -name '*.fsproj' | head -n 1)
if [ -z "${project_file}" ]; then
    echo "No .fsproj file found in ${input_dir}" >&2
    exit 1
fi

# The build is a debug build, so that a stack trace gives the line numbers of the program's files.
# The packages come from the folder that the image fills, because a run has no network.
# MSBuild keeps no worker process alive afterwards, so no process outlives this script.
build_output=$(dotnet msbuild "${project_file}" \
    -restore \
    -property:RestoreSources=/root/.nuget/packages/ \
    -property:ArtifactsPath="${input_dir}/.build" \
    -property:Configuration=debug \
    -property:CustomBeforeMicrosoftCommonTargets=/opt/test-runner/stdout-per-line/StdoutPerLine.targets \
    -verbosity:quiet \
    -nologo \
    -nodeReuse:false \
    -consoleLoggerParameters:NoSummary 2>&1)
build_exit_code=$?

if [ "${build_exit_code}" -ne 0 ]; then
    # The compiler joins the lines of a long message with a control character, which becomes a space here.
    printf '%s\n' "${build_output}" | tr '\035' ' ' >&2
fi

exit "${build_exit_code}"
