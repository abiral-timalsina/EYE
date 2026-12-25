#!/usr/bin/env python3
"""
Extract payloads from PayloadsAllTheThings markdown files into payloads.json.
Scans every top-level category folder, extracts content from markdown code blocks,
and outputs src/Eye/Data/payloads.json as a list of {category, title, payloads} objects.
"""
import json
import os
import re
import shutil
import sys

SOURCE_DIR = r"C:\Users\ABIRAL\Documents\payloads-src"
DATA_DIR = os.path.join(os.getcwd(), "src", "Eye", "Data")
OUTPUT_FILE = os.path.join(DATA_DIR, "payloads.json")
LICENSE_SRC = os.path.join(SOURCE_DIR, "LICENSE")
LICENSE_DST = os.path.join(DATA_DIR, "PAYLOADS-LICENSE.txt")

# Directories to exclude
EXCLUDED_NAMES = {".git", ".github", "_template_vuln", "_LEARNING_AND_SOCIALS"}


def extract_payloads_from_md(filepath):
    """Extract short non-comment lines from markdown code blocks."""
    payloads = set()
    try:
        with open(filepath, "r", encoding="utf-8", errors="replace") as f:
            content = f.read()
    except Exception as e:
        print(f"  WARNING: Could not read {filepath}: {e}")
        return payloads

    # Match markdown code blocks: ``` ... ```
    pattern = re.compile(r"```(?:\w+\n)?([\s\S]*?)```", re.MULTILINE)
    for match in pattern.finditer(content):
        block = match.group(1)
        for line in block.splitlines():
            trimmed = line.strip()
            if not trimmed:
                continue
            if trimmed.startswith("#") or trimmed.startswith("//"):
                continue
            if len(trimmed) > 200:
                continue
            payloads.add(trimmed)

    return payloads


def extract_payloads_fallback(filepath):
    """Fallback: extract non-comment lines from raw markdown when no code blocks found."""
    payloads = set()
    try:
        with open(filepath, "r", encoding="utf-8", errors="replace") as f:
            lines = f.readlines()
    except Exception as e:
        print(f"  WARNING: Could not read {filepath}: {e}")
        return payloads

    for line in lines:
        trimmed = line.strip()
        if not trimmed:
            continue
        if trimmed.startswith("#") or trimmed.startswith("//"):
            continue
        if len(trimmed) > 200:
            continue
        # Skip lines that look like links
        if trimmed.startswith("["):
            continue
        if trimmed.startswith("*"):
            continue
        payloads.add(trimmed)

    return payloads


def main():
    os.makedirs(DATA_DIR, exist_ok=True)

    print("=== Payload Extractor ===")
    print(f"Source: {SOURCE_DIR}")
    print(f"Output: {DATA_DIR}")
    print()

    # Copy LICENSE
    if os.path.exists(LICENSE_SRC):
        shutil.copy2(LICENSE_SRC, LICENSE_DST)
        print(f"Copied LICENSE to {LICENSE_DST}\n")
    else:
        print(f"WARNING: LICENSE not found at {LICENSE_SRC}\n")

    # Get top-level directories
    try:
        entries = os.listdir(SOURCE_DIR)
    except Exception as e:
        print(f"ERROR: Cannot list source directory: {e}")
        sys.exit(1)

    top_dirs = sorted([
        d for d in entries
        if os.path.isdir(os.path.join(SOURCE_DIR, d)) and d not in EXCLUDED_NAMES
    ])

    print(f"Found {len(top_dirs)} top-level categories:\n{', '.join(top_dirs)}\n")

    results = []
    skipped = []

    for dir_name in top_dirs:
        folder_path = os.path.join(SOURCE_DIR, dir_name)

        # Find .md files in this folder (non-recursive)
        try:
            md_files = sorted([
                f for f in os.listdir(folder_path)
                if f.endswith(".md") and os.path.isfile(os.path.join(folder_path, f))
            ])
        except Exception as e:
            reason = f"Cannot list folder: {e}"
            skipped.append(f"{dir_name}: {reason}")
            print(f"SKIPPED '{dir_name}': {reason}")
            continue

        if not md_files:
            reason = "No .md markdown files found in folder"
            skipped.append(f"{dir_name}: {reason}")
            print(f"SKIPPED '{dir_name}': {reason}")
            continue

        all_payloads = set()

        for md_file in md_files:
            md_path = os.path.join(folder_path, md_file)
            payloads = extract_payloads_from_md(md_path)
            all_payloads.update(payloads)

        # Fallback: if no code-block payloads found, try raw line extraction
        if not all_payloads:
            print(f"  '{dir_name}': no code-block payloads, trying fallback line extraction...")
            for md_file in md_files:
                md_path = os.path.join(folder_path, md_file)
                payloads = extract_payloads_fallback(md_path)
                all_payloads.update(payloads)

        payload_list = sorted(all_payloads)
        results.append({
            "category": dir_name,
            "title": dir_name,
            "payloads": payload_list,
        })

        print(f"  [OK] '{dir_name}': {len(payload_list)} payloads extracted")

    # Build JSON output (plain array at top level: list of {category, title, payloads})
    with open(OUTPUT_FILE, "w", encoding="utf-8") as f:
        json.dump(results, f, indent=2, ensure_ascii=False)

    total_payloads = sum(len(r["payloads"]) for r in results)

    print("\n=== Summary ===")
    print(f"Total categories extracted: {len(results)}")
    print(f"Total payloads across all categories: {total_payloads}")
    print(f"Categories skipped (no .md files): {len(skipped)}")
    if skipped:
        print("Skipped details:")
        for s in skipped:
            print(f"  - {s}")
    print(f"\nDone! Output: {OUTPUT_FILE}")


if __name__ == "__main__":
    main()
