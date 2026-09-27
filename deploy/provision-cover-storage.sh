#!/usr/bin/env bash
#
# Provision cover-image storage: RAID 0 across four 12 TB partitions (ADR-0029).
#
# THIS SCRIPT DESTROYS DATA. It creates an array from the partitions named in
# COVER_DISKS and formats it. It refuses to run unless CONFIRM=yes is set.
#
#   CONFIRM=yes ./deploy/provision-cover-storage.sh
#
# WHY RAID 0. ADR-0029. Briefly: FileSystemCoverStore and covers.nginx.conf both
# resolve every path from a single Images__StorageRoot, so a striped array
# satisfies the contract with no code change. The cost is that losing any one
# member loses all 48 TB. Covers are re-acquirable, so this is a re-crawl cost
# rather than data loss - but read the recovery note at the bottom of this file
# before assuming that is cheap.

set -euo pipefail

# ── Configuration ─────────────────────────────────────────────────────────────

# The four 12 TB image partitions. These are PARTITIONS, not whole disks: each
# 16 TB disk is split 12 TB (images) + 4 TB (databases), and the 4 TB half must
# not be touched here.
COVER_DISKS=(${COVER_DISKS:-/dev/sda1 /dev/sdb1 /dev/sdc1 /dev/sdd1})

ARRAY_DEV="${ARRAY_DEV:-/dev/md/covers}"
MOUNT_POINT="${MOUNT_POINT:-/srv/tbs/covers}"

# mdadm's default. Left explicit because mkfs alignment below must match it, and
# a silent default change would misalign the filesystem without failing.
CHUNK_KB="${CHUNK_KB:-512}"

log()  { printf '\033[1;34m==>\033[0m %s\n' "$*"; }
warn() { printf '\033[1;33m[!]\033[0m %s\n' "$*" >&2; }
die()  { printf '\033[1;31m[x]\033[0m %s\n' "$*" >&2; exit 1; }

# ── Guards ────────────────────────────────────────────────────────────────────

[[ "${CONFIRM:-no}" == "yes" ]] || die "Refusing to run. This destroys data on ${COVER_DISKS[*]}. Set CONFIRM=yes."
[[ $EUID -eq 0 ]] || die "Must run as root."

for cmd in mdadm mkfs.xfs blkid lsblk findmnt; do
	command -v "$cmd" >/dev/null || die "Missing required command: $cmd"
done

[[ ${#COVER_DISKS[@]} -eq 4 ]] || die "Expected 4 partitions, got ${#COVER_DISKS[@]}. The stripe width below assumes 4."

for dev in "${COVER_DISKS[@]}"; do
	[[ -b "$dev" ]] || die "Not a block device: $dev"
	# A mounted member means this is almost certainly the wrong device list.
	if findmnt --source "$dev" >/dev/null 2>&1; then
		die "$dev is currently mounted. Refusing to proceed."
	fi
done

log "About to create RAID 0 across:"
lsblk -o NAME,SIZE,TYPE,MOUNTPOINT "${COVER_DISKS[@]}"
warn "RAID 0 has no redundancy. Losing any one of these loses all of it."

# ── Array ─────────────────────────────────────────────────────────────────────

if [[ -e "$ARRAY_DEV" ]]; then
	warn "$ARRAY_DEV already exists; skipping creation."
else
	log "Creating RAID 0 array at $ARRAY_DEV (chunk ${CHUNK_KB}K)"
	mdadm --create "$ARRAY_DEV" \
		--level=0 \
		--raid-devices=4 \
		--chunk="$CHUNK_KB" \
		--name=covers \
		"${COVER_DISKS[@]}"

	# Without this the array is assembled under an arbitrary /dev/mdN on reboot
	# and the fstab UUID entry may race it.
	log "Persisting array definition to /etc/mdadm/mdadm.conf"
	mkdir -p /etc/mdadm
	mdadm --detail --scan | grep -F 'name=' >> /etc/mdadm/mdadm.conf
	update-initramfs -u 2>/dev/null || warn "update-initramfs unavailable; ensure the array assembles at boot."
fi

# ── Filesystem ────────────────────────────────────────────────────────────────

# su/sw must match the array geometry. mkfs.xfs usually detects md geometry, but
# it is set explicitly because a mismatch does not fail - it just misaligns every
# allocation, and the symptom is diffuse slowness that nobody traces back here.
#
# XFS rather than ext4: ~280M files at full catalogue size. ext4 fixes its inode
# count at mkfs time, so sizing it wrong means either exhausting inodes with
# terabytes free or wasting hundreds of gigabytes on an oversized table. XFS
# allocates inodes dynamically. See src/Services/TBS.Services.Images/deploy/README.md.
if blkid "$ARRAY_DEV" >/dev/null 2>&1; then
	warn "$ARRAY_DEV already has a filesystem; skipping mkfs."
else
	log "Creating XFS (su=${CHUNK_KB}k, sw=4)"
	mkfs.xfs -d su="${CHUNK_KB}k",sw=4 -L tbs-covers "$ARRAY_DEV"
fi

# ── Mount ─────────────────────────────────────────────────────────────────────

# noatime: without it every image READ triggers a metadata WRITE. At ~4M requests
# per month against 280M files that is pure write amplification for no benefit.
#
# inode64: the default on modern XFS, but stated explicitly because the failure
# mode of inode32 on a 48 TB volume is ENOSPC on inode allocation while the array
# reports terabytes free - inodes are confined to the first TB.
MOUNT_OPTS="defaults,noatime,inode64"
UUID="$(blkid -s UUID -o value "$ARRAY_DEV")"
[[ -n "$UUID" ]] || die "Could not read UUID for $ARRAY_DEV"

mkdir -p "$MOUNT_POINT"

# By UUID, not by /dev/mdN, which is not stable across reboots.
if grep -q "$UUID" /etc/fstab; then
	warn "fstab already references $UUID; leaving it alone."
else
	log "Adding fstab entry for $UUID"
	printf 'UUID=%s  %s  xfs  %s  0  2\n' "$UUID" "$MOUNT_POINT" "$MOUNT_OPTS" >> /etc/fstab
fi

findmnt "$MOUNT_POINT" >/dev/null 2>&1 || { log "Mounting $MOUNT_POINT"; mount "$MOUNT_POINT"; }

# ── Directory skeleton ────────────────────────────────────────────────────────

# Shard directories are created on demand by FileSystemCoverStore. Only the three
# roots are needed up front. `placeholder` is not optional: covers.nginx.conf
# falls through to /placeholder/{thumb,card,detail}.jpg, which is what lets
# TBS.Web.Api emit a cover URL for every product regardless of acquisition state.
log "Creating directory skeleton"
mkdir -p "$MOUNT_POINT"/{originals,variants,placeholder}

# The containers run as a non-root app user; ADR-0016 requires the bind mount to
# be writable by it without granting the container extra capabilities.
COVERS_UID="${COVERS_UID:-1654}"
chown -R "$COVERS_UID:$COVERS_UID" "$MOUNT_POINT"
chmod 0755 "$MOUNT_POINT"

# ── Verify ────────────────────────────────────────────────────────────────────

log "Verifying"
findmnt -o TARGET,SOURCE,FSTYPE,OPTIONS "$MOUNT_POINT"
cat /proc/mdstat | sed -n "/$(basename "$ARRAY_DEV")/,+2p" || true
df -h "$MOUNT_POINT"

findmnt -no OPTIONS "$MOUNT_POINT" | grep -q noatime || die "noatime is not in effect."

log "Done. Images__StorageRoot should be set to the in-container path for $MOUNT_POINT."

cat <<'EOF'

RECOVERY AFTER DISK FAILURE (ADR-0029)
--------------------------------------
RAID 0 has no rebuild. Losing one member loses the array, and recovery is a full
re-acquisition:

  1. Replace the failed disk and re-run this script.
  2. Invalidate EVERY row in core_product_covers. Not a shard range - the whole
	 table. If this is skipped the worker believes every cover already exists and
	 never re-harvests, so the site serves placeholders indefinitely.
  3. Let TBS.Services.Images re-acquire. Expect MONTHS, not days: ADR-0028 notes
	 backfill is rate-limited per merchant, so a single large marketplace is
	 ~87 days for 30M covers however much parallelism exists elsewhere.

Visitors see placeholders throughout, not errors - covers.nginx.conf already
falls through to /placeholder/$cover_variant.jpg.
EOF
