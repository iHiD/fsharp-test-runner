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
build_dir="${input_dir}/.run-program"

project_file=$(find "${input_dir}" -maxdepth 1 -name '*.fsproj' | head -n 1)
if [ -z "${project_file}" ]; then
    echo "No .fsproj file found in ${input_dir}" >&2
    exit 1
fi
project_name=$(basename "${project_file}" .fsproj)

# The build is a debug build, so that a stack trace gives the line numbers of the program's files.
# It keeps its files in one folder, so a second run of an unchanged program doesn't compile again.
# The packages come from the folder that the image fills, because a run has no network.
build_output=$(dotnet msbuild "${project_file}" \
    -restore \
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
    printf '%s\n' "${build_output}" | tr '\035' ' ' >&2
    exit "${build_exit_code}"
fi

cd "${input_dir}" || exit 1
exec dotnet "${build_dir}/bin/${project_name}/debug/${project_name}.dll"
