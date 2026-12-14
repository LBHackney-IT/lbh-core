#!/bin/bash

set -e

get_latest_production_version() {
  local package=$1 owner=$2 page=1 result="NEXT"

  echo "Fetching latest version for $package from GitHub Packages..." >&2

  while [[ "$result" == "NEXT" ]]; do
    if ! result=$(gh api "/orgs/$owner/packages/nuget/$package/versions?page=$page" \
      --jq '([.[] | select(.name | test("^[0-9]+\\.[0-9]+\\.[0-9]+$"))][0].name) // (if length < 30 then "0.0.0" else "NEXT" end)' 2>/dev/null); then
      if jq -e '.status == "404" or .message == "Package not found." or .message == "Not Found"' >/dev/null 2>&1 <<< "$result"; then
        result="0.0.0"
      else
        echo "Error: GitHub Packages API failed: ${result:-unknown error}" >&2
        return 1
      fi
    fi
    page=$((page + 1))
  done

  echo "$result"
}

get_bump_type_and_distance() {
  local current_branch=$1
  local sha=$2
  local repo=$3

  local bump_type="skip"
  local distance=0
  local bump_branch="$current_branch"

  if [[ "$current_branch" == "release" ]]; then
    echo "Fetching PR details for merge commit $sha..." >&2
    bump_branch=$(gh api "/repos/$repo/commits/$sha/pulls" \
      --jq '.[0].head.ref // empty')
    echo "Detected PR source branch: ${bump_branch:-none}" >&2
  fi

  case "$bump_branch" in
    major/*|minor/*|patch/*)
      bump_type="${bump_branch%%/*}"
      ;;
    *)
      echo "Notice: Branch '$bump_branch' is not major/minor/patch. Skipping publish." >&2
      ;;
  esac

  if [[ "$current_branch" != "release" && "$bump_type" != "skip" ]]; then
    distance=$(git rev-list --count origin/release..HEAD 2>/dev/null || echo "1")
  fi

  echo "$bump_type $distance"
}

calculate_next_version() {
  local current_version=$1
  local bump_type=$2

  IFS='.' read -r maj min patch <<< "$current_version"

  if [ "$bump_type" == "major" ]; then
    maj=$((maj + 1))
    min=0
    patch=0
  elif [ "$bump_type" == "minor" ]; then
    min=$((min + 1))
    patch=0
  elif [ "$bump_type" == "patch" ]; then
    patch=$((patch + 1))
  fi

  echo "${maj}.${min}.${patch}"
}

format_output_version() {
  local base_version=$1
  local branch=$2
  local distance=$3

  if [[ "$branch" == "release" ]]; then
    echo "$base_version"
  else
    local short_sha=$(git rev-parse --short HEAD)
    echo "${base_version}-${short_sha}-p${distance}"
  fi
}

main() {
  local package_name="$1"
  local owner="${GITHUB_REPOSITORY%/*}"
  local branch_name="${GITHUB_REF#refs/heads/}"

  echo "--- Starting version calculation for $package_name ---"

  local latest_version
  latest_version=$(get_latest_production_version "$package_name" "$owner")
  echo "Base production version found: $latest_version"

  local bump_info bump_type distance
  bump_info=$(get_bump_type_and_distance "$branch_name" "$GITHUB_SHA" "$GITHUB_REPOSITORY")
  read -r bump_type distance <<< "$bump_info"

  if [ "$bump_type" == "skip" ]; then
    echo "should_publish=false" >> "$GITHUB_OUTPUT"
    echo "Aborting version calculation."
    exit 0
  fi

  echo "Bump type resolved to: $bump_type (Distance: $distance)"

  local new_base_version=$(calculate_next_version "$latest_version" "$bump_type")
  echo "New base semantic version: $new_base_version"

  local final_version=$(format_output_version "$new_base_version" "$branch_name" "$distance")
  echo "Calculated Version: $final_version"

  # mechanism for preserving variables to next Github Actions step
  echo "version=$final_version" >> "$GITHUB_OUTPUT"
  echo "should_publish=true" >> "$GITHUB_OUTPUT"
}

PACKAGE_NAME="$1"

main "$PACKAGE_NAME"
