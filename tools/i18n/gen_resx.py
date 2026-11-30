"""Generates src/QoraHub.Magazin/Resources/SharedResource*.resx from texts.py and checks
that every L["key"] used in components exists. Exit code 1 on missing keys."""
import os, re, sys
from xml.sax.saxutils import escape
sys.path.insert(0, os.path.dirname(__file__))
from texts import RU, UZ, DYNAMIC

root = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
server = os.path.join(root, "src", "QoraHub.Magazin")
header = '''<?xml version="1.0" encoding="utf-8"?>
<root>
  <resheader name="resmimetype"><value>text/microsoft-resx</value></resheader>
  <resheader name="version"><value>2.0</value></resheader>
  <resheader name="reader"><value>System.Resources.ResXResourceReader, System.Windows.Forms, Version=4.0.0.0, Culture=neutral, PublicKeyToken=b77a5c561934e089</value></resheader>
  <resheader name="writer"><value>System.Resources.ResXResourceWriter, System.Windows.Forms, Version=4.0.0.0, Culture=neutral, PublicKeyToken=b77a5c561934e089</value></resheader>
'''
def write(path, d):
    with open(path, "w", encoding="utf-8") as f:
        f.write(header)
        for k in sorted(d):
            f.write(f'  <data name="{escape(k)}" xml:space="preserve"><value>{escape(d[k])}</value></data>\n')
        f.write("</root>\n")

os.makedirs(os.path.join(server, "Resources"), exist_ok=True)
write(os.path.join(server, "Resources", "SharedResource.resx"), RU)
write(os.path.join(server, "Resources", "SharedResource.uz.resx"), UZ)

used = set()
for dp, _, files in os.walk(os.path.join(server, "Components")):
    for fn in files:
        if fn.endswith(".razor"):
            used |= set(re.findall(r'L\["([A-Za-z0-9_.]+)"', open(os.path.join(dp, fn), encoding="utf-8").read()))
used = {k for k in used if not k.endswith(".")}
# dynamic keys
src = open(os.path.join(root, "src", "QoraHub.Magazin", "Contracts", "Permissions.cs"), encoding="utf-8").read()
perms = re.findall(r'public const string \w+ = "([a-z_.]+)";', src)
used |= {"Perm." + p for p in perms} | {"PermGroup." + p.split(".")[0] for p in perms}
codes = re.findall(r'public const string \w+ = "([a-z_]+)";', open(os.path.join(root, "src", "QoraHub.Magazin", "Contracts", "ApiError.cs"), encoding="utf-8").read())
used |= {"Error." + c for c in codes}
used |= set(DYNAMIC)
missing = sorted(used - RU.keys())
unknown_uz = sorted(UZ.keys() - RU.keys())
missing_uz = sorted(RU.keys() - UZ.keys())  # Phase 11: every text in both languages
if missing or unknown_uz or missing_uz:
    print("MISSING RU:", missing, "UZ not in RU:", unknown_uz, "MISSING UZ:", missing_uz)
    sys.exit(1)
print(f"OK: {len(RU)} ru keys, {len(UZ)} uz keys")
