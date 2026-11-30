#!/bin/sh
# Runs on the mirror server. Both callers validate the destination before SSH or SCP.
set -eu

source_dir="$1/download/$2"
latest_dir="$1/latest/download"
case "$3" in
    prepare)
        mkdir -p "$source_dir" "$latest_dir"
        ;;
    publish)
        for index in partner-index.json partners.json; do
            if [ -f "$source_dir/$index" ] || [ -f "$source_dir/$index.sig" ]; then
                test -s "$source_dir/$index" && test -s "$source_dir/$index.sig" || exit 1
            fi
        done
        # Copy the packs before switching the index. Switch the release manifest last.
        for pack in "$source_dir"/partner-*.zip; do
            if [ -f "$pack" ]; then cp "$pack" "$latest_dir/"; fi
        done
        for index in partner-index.json partners.json release.json; do
            if [ ! -f "$source_dir/$index" ] && [ "$index" != release.json ]; then continue; fi
            cp "$source_dir/$index.sig" "$latest_dir/$index.sig.new"
            cp "$source_dir/$index" "$latest_dir/$index.new"
            mv "$latest_dir/$index.sig.new" "$latest_dir/$index.sig"
            mv "$latest_dir/$index.new" "$latest_dir/$index"
        done
        ;;
    *) exit 2 ;;
esac
