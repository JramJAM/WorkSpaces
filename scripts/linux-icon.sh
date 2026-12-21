#!/bin/bash
# Copyright (C) 2026 JramJAM
# SPDX-License-Identifier: LicenseRef-MIT-Plus-Commons-Clause-1.0
set -euo pipefail
# Older GdkPixbuf versions can't read PNG-compressed ICOs. Reuse the
# 256-pixel PNG verbatim from the shared icon's little-endian directory.
count=$(od -An -tu2 -j4 -N2 -- "$1")
for ((i=0; i<count; i++)); do
    entry=$((6 + 16*i))
    read -r width height < <(od -An -tu1 -j"$entry" -N2 -- "$1")
    ((width == 0 && height == 0)) || continue
    read -r length offset < <(od -An -tu4 -j"$((entry + 8))" -N8 -- "$1")
    [[ $(od -An -tx1 -j"$offset" -N8 -- "$1" | tr -d ' ') == 89504e470d0a1a0a ]] || continue
    dd if="$1" of="$2" iflag=skip_bytes,count_bytes skip="$offset" count="$length" status=none
    [[ $(stat -c%s -- "$2") == "$length" ]]
    exit 0
done
echo 'Expected a 256-pixel PNG in the WorkSpaces icon.' >&2
exit 1
