#!/bin/sh
# Linux/Mono ile söz dizimi kontrolü (gerçek SolidWorks DLL'leri yerine SwStubs.cs taslağı kullanılır).
# Kullanım: sh tools/derleme-kontrol/kontrol.sh   (depo kök klasöründen)
mcs -target:library -out:/tmp/KolayExpert_kontrol.dll -nowarn:618,109 \
  -r:System.Windows.Forms -r:System.Drawing -r:System.Xml -r:System.IO.Compression \
  tools/derleme-kontrol/SwStubs.cs $(find . -name '*.cs' -not -path './bin/*' -not -path './obj/*' -not -path './tools/*')
