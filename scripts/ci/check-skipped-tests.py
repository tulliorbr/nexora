#!/usr/bin/env python3
"""NFR-MNT-03: skipped tests must be visible and justified with an issue reference (e.g. "#123").

Scans TRX reports; prints every skipped test and fails if any has no issue reference in its skip reason.
"""
import glob
import re
import sys
import xml.etree.ElementTree as ET

NS = {"t": "http://microsoft.com/schemas/VisualStudio/TeamTest/2010"}
reports = glob.glob(sys.argv[1] if len(sys.argv) > 1 else "**/*.trx", recursive=True)
skipped, unjustified = [], []
for report in reports:
    root = ET.parse(report).getroot()
    for result in root.iterfind(".//t:UnitTestResult", NS):
        if result.get("outcome") == "NotExecuted":
            reason = " ".join(result.itertext()).strip()
            skipped.append((result.get("testName"), reason))
            if not re.search(r"#\d+|issues/\d+", reason):
                unjustified.append(result.get("testName"))

print(f"TRX reports: {len(reports)} | skipped tests: {len(skipped)}")
for name, reason in skipped:
    print(f"  SKIPPED {name}: {reason or '(no reason)'}")
if unjustified:
    print(f"::error::{len(unjustified)} skipped test(s) without an issue reference")
    sys.exit(1)
