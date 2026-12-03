// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 the-sims-windows-10-compatibility-and-widescreen-fix contributors
// This program is free software: you can redistribute it and/or modify it under the terms of the
// GNU Affero General Public License as published by the Free Software Foundation, either version 3
// of the License, or (at your option) any later version. It is distributed WITHOUT ANY WARRANTY.
// See the LICENSE file or <https://www.gnu.org/licenses/>.
// ddraw.dll - native Exporte, die in SimsWrap.dll (C#) weiterleiten
.assembly extern mscorlib { .publickeytoken = (B7 7A 5C 56 19 34 E0 89) .ver 4:0:0:0 }
.assembly extern SimsWrap { .ver 1:0:0:0 }
.assembly ddraw { .ver 1:0:0:0 }
.module ddraw.dll
.imagebase 0x10000000
.subsystem 0x0002
.corflags 0x00000002

.vtfixup [1] int32 fromunmanaged at VT01
.vtfixup [1] int32 fromunmanaged at VT02
.vtfixup [1] int32 fromunmanaged at VT03
.vtfixup [1] int32 fromunmanaged at VT04
.vtfixup [1] int32 fromunmanaged at VT05
.vtfixup [1] int32 fromunmanaged at VT06
.vtfixup [1] int32 fromunmanaged at VT07
.vtfixup [1] int32 fromunmanaged at VT08
.vtfixup [1] int32 fromunmanaged at VT09
.vtfixup [1] int32 fromunmanaged at VT10
.vtfixup [1] int32 fromunmanaged at VT11
.vtfixup [1] int32 fromunmanaged at VT12
.vtfixup [1] int32 fromunmanaged at VT13
.vtfixup [1] int32 fromunmanaged at VT14
.vtfixup [1] int32 fromunmanaged at VT15
.data VT01 = int32(0)
.data VT02 = int32(0)
.data VT03 = int32(0)
.data VT04 = int32(0)
.data VT05 = int32(0)
.data VT06 = int32(0)
.data VT07 = int32(0)
.data VT08 = int32(0)
.data VT09 = int32(0)
.data VT10 = int32(0)
.data VT11 = int32(0)
.data VT12 = int32(0)
.data VT13 = int32(0)
.data VT14 = int32(0)
.data VT15 = int32(0)

.class public abstract auto ansi sealed DDrawExports extends [mscorlib]System.Object
{
  .method public static int32 modopt([mscorlib]System.Runtime.CompilerServices.CallConvStdcall)
          DirectDrawCreate(native int a, native int b, native int c) cil managed
  {
    .vtentry 1 : 1
    .export [1] as DirectDrawCreate
    .maxstack 3
    ldarg.0
    ldarg.1
    ldarg.2
    call int32 [SimsWrap]SimsWrap.Wrapper::DirectDrawCreate(native int, native int, native int)
    ret
  }
  .method public static int32 modopt([mscorlib]System.Runtime.CompilerServices.CallConvStdcall)
          DirectDrawCreateEx(native int a, native int b, native int c, native int d) cil managed
  {
    .vtentry 2 : 1
    .export [2] as DirectDrawCreateEx
    .maxstack 4
    ldarg.0
    ldarg.1
    ldarg.2
    ldarg.3
    call int32 [SimsWrap]SimsWrap.Wrapper::DirectDrawCreateEx(native int, native int, native int, native int)
    ret
  }
  .method public static int32 modopt([mscorlib]System.Runtime.CompilerServices.CallConvStdcall)
          DirectDrawEnumerateA(native int a, native int b) cil managed
  {
    .vtentry 3 : 1
    .export [3] as DirectDrawEnumerateA
    .maxstack 2
    ldarg.0
    ldarg.1
    call int32 [SimsWrap]SimsWrap.Wrapper::DirectDrawEnumerateA(native int, native int)
    ret
  }
  .method public static int32 modopt([mscorlib]System.Runtime.CompilerServices.CallConvStdcall)
          DirectDrawEnumerateW(native int a, native int b) cil managed
  {
    .vtentry 4 : 1
    .export [4] as DirectDrawEnumerateW
    .maxstack 2
    ldarg.0
    ldarg.1
    call int32 [SimsWrap]SimsWrap.Wrapper::DirectDrawEnumerateW(native int, native int)
    ret
  }
  .method public static int32 modopt([mscorlib]System.Runtime.CompilerServices.CallConvStdcall)
          DirectDrawEnumerateExA(native int a, native int b, native int c) cil managed
  {
    .vtentry 5 : 1
    .export [5] as DirectDrawEnumerateExA
    .maxstack 3
    ldarg.0
    ldarg.1
    ldarg.2
    call int32 [SimsWrap]SimsWrap.Wrapper::DirectDrawEnumerateExA(native int, native int, native int)
    ret
  }
  .method public static int32 modopt([mscorlib]System.Runtime.CompilerServices.CallConvStdcall)
          DirectDrawEnumerateExW(native int a, native int b, native int c) cil managed
  {
    .vtentry 6 : 1
    .export [6] as DirectDrawEnumerateExW
    .maxstack 3
    ldarg.0
    ldarg.1
    ldarg.2
    call int32 [SimsWrap]SimsWrap.Wrapper::DirectDrawEnumerateExW(native int, native int, native int)
    ret
  }
  .method public static int32 modopt([mscorlib]System.Runtime.CompilerServices.CallConvStdcall)
          DirectDrawCreateClipper(native int a, native int b, native int c) cil managed
  {
    .vtentry 7 : 1
    .export [7] as DirectDrawCreateClipper
    .maxstack 3
    ldarg.0
    ldarg.1
    ldarg.2
    call int32 [SimsWrap]SimsWrap.Wrapper::DirectDrawCreateClipper(native int, native int, native int)
    ret
  }
  .method public static int32 modopt([mscorlib]System.Runtime.CompilerServices.CallConvStdcall)
          DllCanUnloadNow() cil managed
  {
    .vtentry 8 : 1
    .export [8] as DllCanUnloadNow
    .maxstack 1
    call int32 [SimsWrap]SimsWrap.Wrapper::DllCanUnloadNow()
    ret
  }
  .method public static int32 modopt([mscorlib]System.Runtime.CompilerServices.CallConvStdcall)
          DllGetClassObject(native int a, native int b, native int c) cil managed
  {
    .vtentry 9 : 1
    .export [9] as DllGetClassObject
    .maxstack 3
    ldarg.0
    ldarg.1
    ldarg.2
    call int32 [SimsWrap]SimsWrap.Wrapper::DllGetClassObject(native int, native int, native int)
    ret
  }
  .method public static int32 modopt([mscorlib]System.Runtime.CompilerServices.CallConvStdcall)
          AcquireDDThreadLock() cil managed
  {
    .vtentry 10 : 1
    .export [10] as AcquireDDThreadLock
    .maxstack 1
    call int32 [SimsWrap]SimsWrap.Wrapper::AcquireDDThreadLock()
    ret
  }
  .method public static int32 modopt([mscorlib]System.Runtime.CompilerServices.CallConvStdcall)
          ReleaseDDThreadLock() cil managed
  {
    .vtentry 11 : 1
    .export [11] as ReleaseDDThreadLock
    .maxstack 1
    call int32 [SimsWrap]SimsWrap.Wrapper::ReleaseDDThreadLock()
    ret
  }
  .method public static int32 modopt([mscorlib]System.Runtime.CompilerServices.CallConvStdcall)
          DDInternalLock(native int a0, native int a1) cil managed
  {
    .vtentry 12 : 1
    .export [12] as DDInternalLock
    .maxstack 2
    ldarg.0
    ldarg.1
    call int32 [SimsWrap]SimsWrap.Wrapper::DDInternalLock(native int, native int)
    ret
  }
  .method public static int32 modopt([mscorlib]System.Runtime.CompilerServices.CallConvStdcall)
          DDInternalUnlock(native int a0) cil managed
  {
    .vtentry 13 : 1
    .export [13] as DDInternalUnlock
    .maxstack 1
    ldarg.0
    call int32 [SimsWrap]SimsWrap.Wrapper::DDInternalUnlock(native int)
    ret
  }
  .method public static int32 modopt([mscorlib]System.Runtime.CompilerServices.CallConvStdcall)
          D3DParseUnknownCommand(native int a0, native int a1) cil managed
  {
    .vtentry 14 : 1
    .export [14] as D3DParseUnknownCommand
    .maxstack 2
    ldarg.0
    ldarg.1
    call int32 [SimsWrap]SimsWrap.Wrapper::D3DParseUnknownCommand(native int, native int)
    ret
  }
  .method public static int32 modopt([mscorlib]System.Runtime.CompilerServices.CallConvStdcall)
          CompleteCreateSysmemSurface(native int a0) cil managed
  {
    .vtentry 15 : 1
    .export [15] as CompleteCreateSysmemSurface
    .maxstack 1
    ldarg.0
    call int32 [SimsWrap]SimsWrap.Wrapper::CompleteCreateSysmemSurface(native int)
    ret
  }
}
