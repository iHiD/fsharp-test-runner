#!/usr/bin/env sh

# Synopsis:
# Test bin/build-program.sh and bin/run-program.sh by building and running each program in program-tests/ with a stand-in for the caller.
# The stand-in makes the two named pipes, answers every call with "ok" and a value of "true",
# and keeps each line it receives, which includes the runner's events.
# A program with an expected_exit_code.txt file must stop with that code, from its build or its run.

# Output:
# Outputs the diff of the expected calls and output against the actual ones.

# Example:
# ./bin/run-program-tests.sh

exit_code=0

for test_dir in program-tests/*; do
    test_dir_name=$(basename "${test_dir}")
    work_dir=$(mktemp -d)
    cp -R "${test_dir}" "${work_dir}/program"

    export INTEROP_CALLS="${work_dir}/calls"
    export INTEROP_REPLIES="${work_dir}/replies"
    mkfifo "${INTEROP_CALLS}" "${INTEROP_REPLIES}"

    # Both pipes are opened for reading and writing, so neither open waits for the program.
    exec 3<>"${INTEROP_CALLS}" 4<>"${INTEROP_REPLIES}"
    while IFS= read -r call <&3; do
        [ "${call}" = "end" ] && break
        printf '%s\n' "${call}" >> "${work_dir}/calls.txt"
        # A line that starts with "@" is an event from the runner, which gets no reply.
        case "${call}" in
            @*) ;;
            *) printf 'ok\ttrue\n' >&4 ;;
        esac
    done &
    caller=$!

    bin/build-program.sh "${work_dir}/program" && bin/run-program.sh "${work_dir}/program" > "${work_dir}/output.txt"
    program_exit_code=$?

    # The stand-in reads every line the scripts sent before this one, then stops.
    echo "end" >&3
    wait "${caller}"
    exec 3>&- 4>&-

    echo "${test_dir_name}: comparing the calls and the output to the expected ones"
    diff "${work_dir}/calls.txt" "${test_dir}/expected_calls.txt" || exit_code=1
    if [ -f "${test_dir}/expected_output.txt" ]; then
        diff "${work_dir}/output.txt" "${test_dir}/expected_output.txt" || exit_code=1
    fi

    expected_exit_code=0
    if [ -f "${test_dir}/expected_exit_code.txt" ]; then
        expected_exit_code=$(cat "${test_dir}/expected_exit_code.txt")
    fi
    if [ "${program_exit_code}" -ne "${expected_exit_code}" ]; then
        echo "${test_dir_name}: the program exited with ${program_exit_code}"
        exit_code=1
    fi

    rm -r "${work_dir}"
done

exit ${exit_code}
