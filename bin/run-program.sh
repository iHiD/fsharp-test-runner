#!/usr/bin/env sh

# Synopsis:
# Build the program in a folder and run it once.

# Arguments:
# $1: path to the folder that holds the program's project file and source files

# Environment:
# INTEROP_CALLS and INTEROP_REPLIES: the paths of two named pipes, set by the caller.
# The program's library sends each call on the first pipe and reads the reply from the second.

# Output:
# The program's own output and exit code. If the program doesn't build, the compiler's
# errors go to standard error and the exit code is that of `dotnet build`.

# Example:
# ./bin/run-program.sh path/to/program/folder/

if [ "$#" -lt 1 ]; then
    echo "usage: ./bin/run-program.sh path/to/program/folder/" >&2
    exit 1
fi

input_dir=$(realpath "${1%/}")

# The program is built and run in a copy of the folder, so that the caller's folder is only read.
# The copy keeps each file's time, and the build's files stay in it. So when the caller runs an
# unchanged program again, MSBuild finds it up to date and doesn't compile it again.
work_dir="${TMPDIR:-/tmp}/run-program-$(printf '%s' "${input_dir}" | cksum | cut -d ' ' -f 1)"
build_dir="${work_dir}/.run-program"
mkdir -p "${work_dir}" && cp -Rp "${input_dir}/." "${work_dir}/" || exit 1

project_file=$(find "${work_dir}" -maxdepth 1 -name '*.fsproj' | head -n 1)
if [ -z "${project_file}" ]; then
    echo "No .fsproj file found in ${input_dir}" >&2
    exit 1
fi
project_name=$(basename "${project_file}" .fsproj)

# The build is a debug build, so that a stack trace gives the line numbers of the program's files.
# The packages come from the folder that the image fills, because a run has no network.
# MSBuild keeps no worker process alive afterwards, so nothing is left running once the program ends.

# This file has MSBuild rewrite the compiled program, so that the program tells the caller each
# line it runs (see src/LineTrace.targets).
line_trace="$(dirname "$(realpath "$0")")/../line-trace/LineTrace.targets"

# The caller learns what this runner can do before the build starts.
if [ -n "${INTEROP_CALLS}" ]; then
    printf '@launched\t0\t{"features":{"tests":["results_per_test","task_ids"],"programs":["stdout","executed_lines"]}}\n' > "${INTEROP_CALLS}"
fi

build_output=$(dotnet msbuild "${project_file}" \
    -restore \
    -property:CustomAfterMicrosoftCommonTargets="${line_trace}" \
    -property:RestoreSources=/root/.nuget/packages/ \
    -property:ArtifactsPath="${build_dir}" \
    -property:Configuration=debug \
    -verbosity:quiet \
    -nologo \
    -nodeReuse:false \
    -consoleLoggerParameters:NoSummary 2>&1)
build_exit_code=$?

if [ "${build_exit_code}" -ne 0 ]; then
    # The compiler joins the lines of a long message with a control character, which becomes a space here.
    # Its messages name the files in the copy, and the caller knows them by their own paths.
    printf '%s\n' "${build_output}" | tr '\035' ' ' | sed "s|${work_dir}/|${input_dir}/|g" >&2
    exit "${build_exit_code}"
fi

cd "${work_dir}" || exit 1
exec dotnet "${build_dir}/bin/${project_name}/debug/${project_name}.dll"
