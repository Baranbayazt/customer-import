"""Fails when merged Cobertura line or branch coverage is below the given thresholds."""
import sys
import xml.etree.ElementTree as ET

report, min_line, min_branch = sys.argv[1], float(sys.argv[2]), float(sys.argv[3])
root = ET.parse(report).getroot()
line = float(root.get("line-rate")) * 100
branch = float(root.get("branch-rate")) * 100
print(f"line {line:.1f}% (min {min_line}%), branch {branch:.1f}% (min {min_branch}%)")
if line < min_line or branch < min_branch:
    sys.exit(1)
