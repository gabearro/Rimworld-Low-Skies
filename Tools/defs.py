"""Helpers shared by the vehicle, research and weapon generators."""
from pathlib import Path
import xml.etree.ElementTree as ET
import json
root=Path(__file__).resolve().parents[1]
mod=root/'Mod'
def add(parent,name,text=None,**attrs):
    elem=ET.SubElement(parent,name,**attrs)
    if text is not None:elem.text=str(text)
    return elem
def fields(parent,**items):
    for name,val in items.items():add(parent,name,val)
def listing(parent,name,items):
    e=add(parent,name)
    for value in items:add(e,'li',value)
    return e
def write(dest,tree):
    dest.parent.mkdir(parents=True,exist_ok=True)
    ET.indent(tree,space='  ')
    ET.ElementTree(tree).write(dest,encoding='utf-8',xml_declaration=True)
def point(*args):return '('+', '.join('%g'%a for a in args)+')'
