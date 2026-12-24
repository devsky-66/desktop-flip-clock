#!/bin/bash
# 编译翻页时钟（Git Bash）。
# 使用 Windows 内置 .NET Framework 4.8 csc，语言版本为 C# 5：
# 代码中不能使用局部函数、?.、$"" 插值等新语法。
set -e
ROOT="$(cd "$(dirname "$0")/.." && pwd)"
SRC="$ROOT/src"
ASSETS="$ROOT/assets"
OUT="$ROOT/dist"
mkdir -p "$OUT"

CSC="/c/Windows/Microsoft.NET/Framework64/v4.0.30319/csc.exe"
REF="/c/Program Files (x86)/Reference Assemblies/Microsoft/Framework/.NETFramework/v4.8"
if [ ! -d "$REF" ]; then REF="/c/Windows/Microsoft.NET/Framework64/v4.0.30319"; fi

CSC_WIN="$(cygpath -w "$CSC")"
RSP_WIN="$(cygpath -w "$OUT/rsp.txt")"
OUT_EXE_WIN="$(cygpath -w "$OUT/FlipClock.exe")"

{
  printf '%s\r\n' '-nologo'
  printf '%s\r\n' '-nostdlib+'
  printf '%s\r\n' '-target:winexe'
  printf '%s\r\n' '-platform:anycpu'
  printf '%s\r\n' '-optimize+'
  printf '%s\r\n' '-codepage:65001'
  printf '%s\r\n' "-out:\"$OUT_EXE_WIN\""
  if [ -f "$ASSETS/app.ico" ]; then
    printf '%s\r\n' "-win32icon:\"$(cygpath -w "$ASSETS/app.ico")\""
    # 同时嵌成清单资源，App.LoadIcon() 靠它给托盘图标取图
    printf '%s\r\n' "-resource:\"$(cygpath -w "$ASSETS/app.ico")\",app.ico"
  fi
  if [ -f "$ASSETS/app.manifest" ]; then
    printf '%s\r\n' "-win32manifest:\"$(cygpath -w "$ASSETS/app.manifest")\""
  fi
  for n in mscorlib System System.Core System.Xml System.Data System.Drawing \
           System.Windows.Forms System.Runtime.Serialization System.Xaml \
           WindowsBase PresentationCore PresentationFramework; do
    printf '%s\r\n' "-r:\"$(cygpath -w "$REF/$n.dll")\""
  done
  for f in "$SRC"/*.cs; do
    printf '%s\r\n' "\"$(cygpath -w "$f")\""
  done
} > "$OUT/rsp.txt"

echo "==> 编译 $OUT/FlipClock.exe"
cd "$OUT"
cmd //c "$CSC_WIN /noconfig @rsp.txt"
ls -la "$OUT/FlipClock.exe"
