using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.IO;
using System.Media;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;
using Microsoft.Win32;

[assembly: AssemblyTitle(ZhCommunityTrainer.UiText.MainWindowTitle)]
[assembly: AssemblyDescription("Trainer for TheSuperHackers GeneralsGameCode (weekly-2026-12-11)")]
[assembly: AssemblyCopyright("Copyright (C) 2026 Mr.chen (Dreamry2C) - GNU GPL v3.0")]
[assembly: AssemblyVersion("2026.12.11.0")]
[assembly: AssemblyFileVersion("2026.12.11.0")]
[assembly: AssemblyInformationalVersion("v2026-12-11")]

namespace ZhCommunityTrainer
{
    internal static class NativeMethods
    {
        public const uint PROCESS_VM_READ = 0x0010;
        public const uint PROCESS_VM_WRITE = 0x0020;
        public const uint PROCESS_VM_OPERATION = 0x0008;
        public const uint PROCESS_QUERY_INFORMATION = 0x0400;
        public const uint PAGE_EXECUTE_READWRITE = 0x40;
        public const uint MEM_COMMIT = 0x1000;
        public const uint MEM_RESERVE = 0x2000;
        public const uint MEM_RELEASE = 0x8000;

        [DllImport("kernel32.dll", SetLastError = true)]
        public static extern IntPtr OpenProcess(uint dwDesiredAccess, bool bInheritHandle, int dwProcessId);

        [DllImport("kernel32.dll", SetLastError = true)]
        public static extern bool CloseHandle(IntPtr hObject);

        [DllImport("kernel32.dll", SetLastError = true)]
        public static extern bool ReadProcessMemory(
            IntPtr hProcess,
            IntPtr lpBaseAddress,
            [Out] byte[] lpBuffer,
            int dwSize,
            out int lpNumberOfBytesRead);

        [DllImport("kernel32.dll", SetLastError = true)]
        public static extern bool WriteProcessMemory(
            IntPtr hProcess,
            IntPtr lpBaseAddress,
            byte[] lpBuffer,
            int nSize,
            out int lpNumberOfBytesWritten);

        [DllImport("kernel32.dll", SetLastError = true)]
        public static extern bool VirtualProtectEx(
            IntPtr hProcess,
            IntPtr lpAddress,
            UIntPtr dwSize,
            uint flNewProtect,
            out uint lpflOldProtect);

        [DllImport("kernel32.dll", SetLastError = true)]
        public static extern IntPtr VirtualAllocEx(
            IntPtr hProcess,
            IntPtr lpAddress,
            UIntPtr dwSize,
            uint flAllocationType,
            uint flProtect);

        [DllImport("kernel32.dll", SetLastError = true)]
        public static extern bool VirtualFreeEx(
            IntPtr hProcess,
            IntPtr lpAddress,
            UIntPtr dwSize,
            uint dwFreeType);

        [DllImport("kernel32.dll", SetLastError = true)]
        public static extern bool FlushInstructionCache(
            IntPtr hProcess,
            IntPtr lpBaseAddress,
            UIntPtr dwSize);

        [DllImport("user32.dll")]
        public static extern IntPtr GetForegroundWindow();

        [DllImport("user32.dll")]
        public static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);

        [DllImport("user32.dll")]
        public static extern short GetAsyncKeyState(int vKey);

        [DllImport("user32.dll")]
        public static extern bool SetProcessDPIAware();

        [DllImport("user32.dll")]
        public static extern bool ReleaseCapture();

        [DllImport("user32.dll")]
        public static extern IntPtr SendMessage(IntPtr hWnd, int msg, int wParam, int lParam);

        [StructLayout(LayoutKind.Sequential)]
        public struct RECT
        {
            public int Left;
            public int Top;
            public int Right;
            public int Bottom;
        }

        public const int WM_NCHITTEST = 0x0084;
        public const int WM_NCLBUTTONDOWN = 0x00A1;
        public const int WM_SIZING = 0x0214;
        public const int HTTRANSPARENT = -1;
        public const int HTCAPTION = 0x0002;
        public const int HTLEFT = 10;
        public const int HTRIGHT = 11;
        public const int HTTOP = 12;
        public const int HTTOPLEFT = 13;
        public const int HTTOPRIGHT = 14;
        public const int HTBOTTOM = 15;
        public const int HTBOTTOMLEFT = 16;
        public const int HTBOTTOMRIGHT = 17;
        public const int WMSZ_LEFT = 1;
        public const int WMSZ_RIGHT = 2;
        public const int WMSZ_TOP = 3;
        public const int WMSZ_TOPLEFT = 4;
        public const int WMSZ_TOPRIGHT = 5;
        public const int WMSZ_BOTTOM = 6;
        public const int WMSZ_BOTTOMLEFT = 7;
        public const int WMSZ_BOTTOMRIGHT = 8;
    }

    internal struct PatternToken
    {
        public bool IsWildcard;
        public byte Value;
    }

    internal struct CodeSectionInfo
    {
        public string Name;
        public uint VirtualAddress;
        public uint VirtualSize;
        public uint RawOffset;
        public uint RawSize;
        public uint Characteristics;
    }

    internal struct PeLayout
    {
        public uint ImageBase;
        public List<CodeSectionInfo> Sections;
    }

    internal static class AobScanner
    {
        public static PatternToken[] ParsePattern(string patternText)
        {
            string[] parts = patternText.Split(new char[] { ' ', '\t', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
            PatternToken[] tokens = new PatternToken[parts.Length];
            for (int i = 0; i < parts.Length; i++)
            {
                string t = parts[i];
                if (t == "?" || t == "??")
                {
                    tokens[i] = new PatternToken { IsWildcard = true, Value = 0 };
                }
                else
                {
                    tokens[i] = new PatternToken { IsWildcard = false, Value = Convert.ToByte(t, 16) };
                }
            }
            return tokens;
        }

        public static PeLayout ParsePeHeader(byte[] headerBytes)
        {
            PeLayout layout = new PeLayout();
            layout.Sections = new List<CodeSectionInfo>();
            if (headerBytes == null || headerBytes.Length < 0x100)
            {
                return layout;
            }
            if (BitConverter.ToUInt16(headerBytes, 0) != 0x5A4D)
            {
                return layout;
            }
            int peOffset = BitConverter.ToInt32(headerBytes, 0x3C);
            if (peOffset <= 0 || peOffset + 24 > headerBytes.Length)
            {
                return layout;
            }
            if (BitConverter.ToUInt32(headerBytes, peOffset) != 0x00004550)
            {
                return layout;
            }
            ushort numSections = BitConverter.ToUInt16(headerBytes, peOffset + 6);
            ushort optHeaderSize = BitConverter.ToUInt16(headerBytes, peOffset + 20);
            if (peOffset + 24 + 32 <= headerBytes.Length)
            {
                layout.ImageBase = BitConverter.ToUInt32(headerBytes, peOffset + 52);
            }
            int secTableOffset = peOffset + 24 + optHeaderSize;
            for (int i = 0; i < numSections; i++)
            {
                int off = secTableOffset + i * 40;
                if (off + 40 > headerBytes.Length)
                {
                    break;
                }
                string secName = Encoding.ASCII.GetString(headerBytes, off, 8).TrimEnd('\0');
                CodeSectionInfo info = new CodeSectionInfo();
                info.Name = secName;
                info.VirtualSize = BitConverter.ToUInt32(headerBytes, off + 8);
                info.VirtualAddress = BitConverter.ToUInt32(headerBytes, off + 12);
                info.RawSize = BitConverter.ToUInt32(headerBytes, off + 16);
                info.RawOffset = BitConverter.ToUInt32(headerBytes, off + 20);
                info.Characteristics = BitConverter.ToUInt32(headerBytes, off + 36);
                layout.Sections.Add(info);
            }
            return layout;
        }

        public static List<uint> ScanBuffer(byte[] buffer, uint baseVa, PatternToken[] tokens, int maxHits)
        {
            List<uint> hits = new List<uint>();
            if (buffer == null || tokens == null || tokens.Length == 0 || buffer.Length < tokens.Length)
            {
                return hits;
            }
            int patLen = tokens.Length;
            int limit = buffer.Length - patLen;
            int anchorIdx = -1;
            for (int j = 0; j < patLen; j++)
            {
                if (!tokens[j].IsWildcard)
                {
                    anchorIdx = j;
                    break;
                }
            }
            if (anchorIdx < 0)
            {
                return hits;
            }
            byte anchorByte = tokens[anchorIdx].Value;
            for (int i = 0; i <= limit; i++)
            {
                if (buffer[i + anchorIdx] != anchorByte)
                {
                    continue;
                }
                bool matched = true;
                for (int j = 0; j < patLen; j++)
                {
                    if (!tokens[j].IsWildcard && buffer[i + j] != tokens[j].Value)
                    {
                        matched = false;
                        break;
                    }
                }
                if (matched)
                {
                    hits.Add(baseVa + (uint)i);
                    if (maxHits > 0 && hits.Count >= maxHits)
                    {
                        break;
                    }
                }
            }
            return hits;
        }
    }

    internal sealed class SignatureSet
    {
        public uint PtrThePlayerList;
        public uint PtrTheInGameUI;
        public uint PtrTheWritableGlobalData;

        public uint MatchDozerBuild;
        public uint MatchWeaponAmmo;
        public uint MatchProduction;
        public uint MatchShroudGetStatus;
        public uint MatchShroudGetStatusWorld;
        public uint MatchShroudFlatTerrain;
        public uint MatchShroudW3DRenderCopy;
        public uint MatchShroudW3DRelease;
        public uint MatchShroudPartStatus;
        public uint MatchShroudRadarDraw;
        public uint MatchStealthCalcLook;
        public uint MatchStealthRadarRender;
        public uint MatchObjGetControllingPlayer;

        public uint ObjTeamOffset;
        public byte TeamProtoOffset;
        public byte ProtoOwnerOffset;

        public int ResolvedCount;
        public List<string> DiagnosticLines = new List<string>();

        public bool IsReady
        {
            get { return ResolvedCount == 15; }
        }
    }

    internal sealed class CodePatch
    {
        public string Name;
        public uint Address;
        public byte[] PatchedBytes;
        public byte[] OriginalBytes;
        public bool Applied;

        public CodePatch(string name, uint address, byte[] patchedBytes, byte[] originalBytes)
        {
            Name = name;
            Address = address;
            PatchedBytes = patchedBytes;
            OriginalBytes = originalBytes;
        }
    }

    internal sealed class X86Emitter
    {
        private readonly uint _baseVa;
        private readonly List<byte> _buf = new List<byte>();
        private readonly Dictionary<string, int> _labels = new Dictionary<string, int>();
        private readonly List<RelFixup> _fixups = new List<RelFixup>();

        private struct RelFixup
        {
            public int DispOffset;
            public int NextIpOffset;
            public string TargetLabel;
            public uint AbsoluteTarget;
            public bool IsShort;
        }

        public X86Emitter(uint baseVa)
        {
            _baseVa = baseVa;
        }

        public int Position
        {
            get { return _buf.Count; }
        }

        public uint CurrentVa
        {
            get { return _baseVa + (uint)_buf.Count; }
        }

        public void Reserve(int count)
        {
            for (int i = 0; i < count; i++) _buf.Add(0);
        }

        public void Align(int alignment)
        {
            while ((_buf.Count % alignment) != 0) _buf.Add(0x90);
        }

        public void Mark(string label)
        {
            _labels[label] = _buf.Count;
        }

        public void EmitByte(byte b)
        {
            _buf.Add(b);
        }

        public void EmitBytes(params byte[] bytes)
        {
            if (bytes == null) return;
            for (int i = 0; i < bytes.Length; i++) _buf.Add(bytes[i]);
        }

        public void EmitUInt32(uint v)
        {
            EmitBytes(BitConverter.GetBytes(v));
        }

        public void EmitJmpLabel(string label)
        {
            EmitByte(0xE9);
            int dispOff = _buf.Count;
            EmitUInt32(0);
            _fixups.Add(new RelFixup { DispOffset = dispOff, NextIpOffset = _buf.Count, TargetLabel = label, IsShort = false });
        }

        public void EmitCallLabel(string label)
        {
            EmitByte(0xE8);
            int dispOff = _buf.Count;
            EmitUInt32(0);
            _fixups.Add(new RelFixup { DispOffset = dispOff, NextIpOffset = _buf.Count, TargetLabel = label, IsShort = false });
        }

        public void EmitJzShort(string label)
        {
            EmitByte(0x74);
            int dispOff = _buf.Count;
            EmitByte(0);
            _fixups.Add(new RelFixup { DispOffset = dispOff, NextIpOffset = _buf.Count, TargetLabel = label, IsShort = true });
        }

        public void EmitJmpAbs(uint targetVa)
        {
            EmitByte(0xE9);
            int dispOff = _buf.Count;
            EmitUInt32(0);
            _fixups.Add(new RelFixup { DispOffset = dispOff, NextIpOffset = _buf.Count, TargetLabel = null, AbsoluteTarget = targetVa, IsShort = false });
        }

        public byte[] Build()
        {
            byte[] arr = _buf.ToArray();
            for (int i = 0; i < _fixups.Count; i++)
            {
                RelFixup f = _fixups[i];
                uint targetVa = f.TargetLabel != null ? (_baseVa + (uint)_labels[f.TargetLabel]) : f.AbsoluteTarget;
                uint nextIpVa = _baseVa + (uint)f.NextIpOffset;
                long rel = (long)targetVa - (long)nextIpVa;
                if (f.IsShort)
                {
                    if (rel < -128 || rel > 127)
                    {
                        throw new InvalidOperationException("Short branch out of range: " + f.TargetLabel);
                    }
                    arr[f.DispOffset] = unchecked((byte)(sbyte)rel);
                }
                else
                {
                    byte[] rb = BitConverter.GetBytes(unchecked((int)rel));
                    Buffer.BlockCopy(rb, 0, arr, f.DispOffset, 4);
                }
            }
            return arr;
        }
    }

    internal static class SignatureDefinitions
    {
        public const string PatThePlayerList = "84 C0 75 0E 8B 0D ?? ?? ?? ?? 8B 49 0C E9 ?? ?? ?? ?? C3";
        public const string PatTheInGameUI = "8B 0D ?? ?? ?? ?? 8B 11 FF 92 D8 00 00 00 50 8D";
        public const string PatTheWritableGlobalData = "8B 0D ?? ?? ?? ?? 8A 81 71 0A 00 00 84 C0 B8 01 00 00 00 74 04";
        public const string PatDozerBuild = "D9 05 ?? ?? ?? ?? D8 74 24 14 D9 86 9C 01 00 00 D8 C1 D9 9E 9C 01 00 00 8B 03 DD D8 89 44 24 10 FF 50 10 D8 74 24 14";
        public const string PatWeaponAmmo = "8B 4E 30 8B 46 14 49 48 89 4E 30 89 46 14 0F 85";
        public const string PatProduction = "DB 47 14 89 44 24 10 DB 44 24 10 DE F9 D8 0D ?? ?? ?? ?? D9 57 10 D8 1D ?? ?? ?? ?? DF E0 F6 C4 01 0F 85";
        public const string PatShroudGetStatus = "57 8B 7C 24 08 85 FF 7D 09 B8 02 00 00 00 5F C2 0C 00";
        public const string PatShroudGetStatusWorld = "55 8B EC 83 EC 08 8B 45 0C 8B D1 53 56 D9 00 D8 62 10";
        public const string PatShroudFlatTerrain = "8B 87 8C 05 00 00 85 C0 75 25 8B 8F 38 05 00 00 85 C9 74 1B";
        public const string PatShroudW3DRenderCopy = "8B D8 8A 46 35 84 C0 89 5D EC 74 10 8A 56 36 53 52 8B CE C6 46 35 00 E8 ?? ?? ?? ?? 8B 46 20";
        public const string PatShroudPartStatus = "8A 48 44 84 C9 75 13 8B 4C 24 0C 33 C0 C7 44 8E 30 00 00 00 00 5E 59 C2 04 00 57 8B 7C 24 10 8B 44 BE 30";
        public const string PatShroudRadarDraw = "8B 0D ?? ?? ?? ?? 8A 81 71 0A 00 00 84 C0 74 2D 8B 44 24 1C 6A 02 6A FF";
        public const string PatStealthCalcLook = "A9 00 00 02 00 89 4C 24 10 74 14 33 C0 83 FE 02 0F 94 C0 5F 5E 83 C0 03 5D 83 C4 08 C2 08 00 8B C6 5F 83 E8 02 5E F7 D8 1B C0 5D 83 E0 04 40";
        public const string PatStealthRadarRender = "8B 86 E0 01 00 00 8B 0D ?? ?? ?? ?? 50 E8 ?? ?? ?? ?? 85 C0 75 24 8B 86 ?? 00 00 00 A9 00 00 01 00 74 17 A9 00 00 02 00 75 10";
        public const string PatObjGetControllingPlayer = "8B 89 ?? ?? 00 00 85 C9 74 05 E9 ?? ?? ?? ?? 33 C0 C3";

        public static SignatureSet ResolveFromBuffer(byte[] codeBuf, uint codeBaseVa)
        {
            SignatureSet set = new SignatureSet();

            uint hitPlayerList = FindUnique(codeBuf, codeBaseVa, "ThePlayerList", PatThePlayerList, set.DiagnosticLines);
            if (hitPlayerList != 0)
            {
                int off = (int)(hitPlayerList - codeBaseVa) + 6;
                if (off + 4 <= codeBuf.Length)
                {
                    set.PtrThePlayerList = BitConverter.ToUInt32(codeBuf, off);
                    set.ResolvedCount++;
                    set.DiagnosticLines.Add(string.Format("  -> PtrThePlayerList = 0x{0:X8}", set.PtrThePlayerList));
                }
            }

            uint hitInGameUI = FindUnique(codeBuf, codeBaseVa, "TheInGameUI", PatTheInGameUI, set.DiagnosticLines);
            if (hitInGameUI != 0)
            {
                int off = (int)(hitInGameUI - codeBaseVa) + 2;
                if (off + 4 <= codeBuf.Length)
                {
                    set.PtrTheInGameUI = BitConverter.ToUInt32(codeBuf, off);
                    set.ResolvedCount++;
                    set.DiagnosticLines.Add(string.Format("  -> PtrTheInGameUI = 0x{0:X8}", set.PtrTheInGameUI));
                }
            }

            uint hitGlobalData = FindUnique(codeBuf, codeBaseVa, "TheWritableGlobalData", PatTheWritableGlobalData, set.DiagnosticLines);
            if (hitGlobalData != 0)
            {
                int off = (int)(hitGlobalData - codeBaseVa) + 2;
                if (off + 4 <= codeBuf.Length)
                {
                    set.PtrTheWritableGlobalData = BitConverter.ToUInt32(codeBuf, off);
                    set.ResolvedCount++;
                    set.DiagnosticLines.Add(string.Format("  -> PtrTheWritableGlobalData = 0x{0:X8}", set.PtrTheWritableGlobalData));
                }
            }

            set.MatchDozerBuild = FindUnique(codeBuf, codeBaseVa, "DozerBuild_F3", PatDozerBuild, set.DiagnosticLines);
            if (set.MatchDozerBuild != 0) set.ResolvedCount++;

            set.MatchWeaponAmmo = FindUnique(codeBuf, codeBaseVa, "WeaponAmmo_F4", PatWeaponAmmo, set.DiagnosticLines);
            if (set.MatchWeaponAmmo != 0) set.ResolvedCount++;

            set.MatchProduction = FindUnique(codeBuf, codeBaseVa, "Production_ShiftF", PatProduction, set.DiagnosticLines);
            if (set.MatchProduction != 0) set.ResolvedCount++;

            set.MatchShroudGetStatus = FindUnique(codeBuf, codeBaseVa, "Shroud_GetStatus", PatShroudGetStatus, set.DiagnosticLines);
            if (set.MatchShroudGetStatus != 0) set.ResolvedCount++;

            set.MatchShroudGetStatusWorld = FindUnique(codeBuf, codeBaseVa, "Shroud_GetStatusWorld", PatShroudGetStatusWorld, set.DiagnosticLines);
            if (set.MatchShroudGetStatusWorld != 0) set.ResolvedCount++;

            set.MatchShroudFlatTerrain = FindUnique(codeBuf, codeBaseVa, "Shroud_FlatTerrain", PatShroudFlatTerrain, set.DiagnosticLines);
            if (set.MatchShroudFlatTerrain != 0) set.ResolvedCount++;

            set.MatchShroudW3DRenderCopy = FindUnique(codeBuf, codeBaseVa, "Shroud_W3DRenderCopy", PatShroudW3DRenderCopy, set.DiagnosticLines);
            if (set.MatchShroudW3DRenderCopy != 0)
            {
                int startOff = (int)(set.MatchShroudW3DRenderCopy - codeBaseVa);
                int maxScan = Math.Min(startOff + 0x100, codeBuf.Length - 6);
                for (int i = startOff + 32; i <= maxScan; i++)
                {
                    if (codeBuf[i] == 0x8B && codeBuf[i + 1] == 0x5D && codeBuf[i + 2] == 0xEC &&
                        codeBuf[i + 3] == 0x8B && codeBuf[i + 4] == 0xCB && codeBuf[i + 5] == 0xE8)
                    {
                        set.MatchShroudW3DRelease = codeBaseVa + (uint)i;
                        set.ResolvedCount++;
                        set.DiagnosticLines.Add(string.Format("  -> ShroudRelease = 0x{0:X8}", set.MatchShroudW3DRelease));
                        break;
                    }
                }
            }

            set.MatchShroudPartStatus = FindUnique(codeBuf, codeBaseVa, "Shroud_PartObjStatus", PatShroudPartStatus, set.DiagnosticLines);
            if (set.MatchShroudPartStatus != 0) set.ResolvedCount++;

            set.MatchShroudRadarDraw = FindUnique(codeBuf, codeBaseVa, "Shroud_RadarDraw", PatShroudRadarDraw, set.DiagnosticLines);
            if (set.MatchShroudRadarDraw != 0) set.ResolvedCount++;

            set.MatchStealthCalcLook = FindUnique(codeBuf, codeBaseVa, "Stealth_CalcLook", PatStealthCalcLook, set.DiagnosticLines);
            if (set.MatchStealthCalcLook != 0) set.ResolvedCount++;

            set.MatchStealthRadarRender = FindUnique(codeBuf, codeBaseVa, "Stealth_RadarRender", PatStealthRadarRender, set.DiagnosticLines);
            if (set.MatchStealthRadarRender != 0) set.ResolvedCount++;

            uint hitCtrl = FindUnique(codeBuf, codeBaseVa, "Obj_GetControllingPlayer", PatObjGetControllingPlayer, set.DiagnosticLines);
            if (hitCtrl != 0)
            {
                set.MatchObjGetControllingPlayer = hitCtrl;
                int off = (int)(hitCtrl - codeBaseVa);
                if (off + 18 <= codeBuf.Length)
                {
                    uint objTeamOff = BitConverter.ToUInt32(codeBuf, off + 2);
                    int relTeamCtrl = BitConverter.ToInt32(codeBuf, off + 11);
                    uint teamGetCtrlVa = (uint)((int)(hitCtrl + 15) + relTeamCtrl);
                    int teamOff = (int)(teamGetCtrlVa - codeBaseVa);
                    if (teamOff >= 0 && teamOff + 7 <= codeBuf.Length &&
                        codeBuf[teamOff] == 0x8B && codeBuf[teamOff + 1] == 0x41 &&
                        codeBuf[teamOff + 3] == 0x8B && codeBuf[teamOff + 4] == 0x40 &&
                        codeBuf[teamOff + 6] == 0xC3)
                    {
                        set.ObjTeamOffset = objTeamOff;
                        set.TeamProtoOffset = codeBuf[teamOff + 2];
                        set.ProtoOwnerOffset = codeBuf[teamOff + 5];
                        set.ResolvedCount++;
                        set.DiagnosticLines.Add(string.Format(
                            "  -> ObjTeam=0x{0:X}, TeamProto=0x{1:X}, ProtoOwner=0x{2:X}",
                            set.ObjTeamOffset,
                            set.TeamProtoOffset,
                            set.ProtoOwnerOffset));
                    }
                    else
                    {
                        set.DiagnosticLines.Add("  -> [FAIL] Team::getControllingPlayer layout mismatch");
                    }
                }
            }

            return set;
        }

        private static uint FindUnique(byte[] buf, uint baseVa, string label, string pattern, List<string> log)
        {
            PatternToken[] toks = AobScanner.ParsePattern(pattern);
            List<uint> hits = AobScanner.ScanBuffer(buf, baseVa, toks, 2);
            if (hits.Count == 1)
            {
                log.Add(string.Format("[OK] {0}: 0x{1:X8}", label, hits[0]));
                return hits[0];
            }
            log.Add(string.Format("[FAIL] {0}: hits={1}", label, hits.Count));
            return 0;
        }
    }

    internal sealed class GameTrainerBackend : IDisposable
    {
        public int AttachedPid { get; private set; }
        public IntPtr ProcessHandle { get; private set; }
        public SignatureSet Signatures { get; private set; }

        public const uint DefaultGrantMoney = 200000000u;

        private bool _selfOnlyScope = true;
        public bool SelfOnlyScope
        {
            get { return _selfOnlyScope; }
            set
            {
                _selfOnlyScope = value;
                SyncScopeFlagToGame();
            }
        }

        public enum AttachFailureReason
        {
            None = 0,
            Waiting = 1,
            OriginalExeDetected = 2,
            IncompatibleZhExe = 3
        }

        public bool LockEnergy { get; set; }
        public bool FastBuildEnabled { get; private set; }
        public bool AmmoPatchEnabled { get; private set; }
        public bool ProductionPatchEnabled { get; private set; }
        public bool RevealMapEnabled { get; private set; }
        public bool RevealStealthEnabled { get; private set; }
        public AttachFailureReason AttachFailure { get; private set; }
        public string DetectedUnsupportedExe { get; private set; }

        private uint _caveBase;
        private const uint CaveSize = 4096;

        // Tracked objects: objPtr -> objId (validate objId before touching memory)
        private readonly Dictionary<uint, uint> _invincibleObjects = new Dictionary<uint, uint>();
        private readonly Dictionary<uint, uint> _ammoObjects = new Dictionary<uint, uint>();

        private readonly List<CodePatch> _fastBuildPatches = new List<CodePatch>();
        private readonly List<CodePatch> _ammoPatches = new List<CodePatch>();
        private readonly List<CodePatch> _productionPatches = new List<CodePatch>();
        private readonly List<CodePatch> _revealPatches = new List<CodePatch>();
        private readonly List<CodePatch> _revealStealthPatches = new List<CodePatch>();

        public int InvincibleCount { get { return _invincibleObjects.Count; } }
        public int AmmoTrackedCount { get { return _ammoObjects.Count; } }

        public bool IsAttached
        {
            get { return ProcessHandle != IntPtr.Zero && Signatures != null && Signatures.IsReady; }
        }

        private static void DisposeProcessArray(Process[] procs)
        {
            if (procs == null) return;
            for (int i = 0; i < procs.Length; i++)
            {
                try { if (procs[i] != null) procs[i].Dispose(); } catch { }
            }
        }

        private static string DetectOriginalExeProcess()
        {
            Process[] gens = null;
            try
            {
                gens = Process.GetProcessesByName("generals");
                if (gens != null && gens.Length > 0)
                {
                    return "Generals.exe";
                }
            }
            catch
            {
            }
            finally
            {
                DisposeProcessArray(gens);
            }

            Process[] gdat = null;
            try
            {
                gdat = Process.GetProcessesByName("game.dat");
                if (gdat != null)
                {
                    for (int i = 0; i < gdat.Length; i++)
                    {
                        string title = gdat[i].MainWindowTitle ?? "";
                        if (title.IndexOf("Generals", StringComparison.OrdinalIgnoreCase) >= 0 ||
                            title.IndexOf("绝命时刻", StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            return "game.dat";
                        }
                    }
                }
            }
            catch
            {
            }
            finally
            {
                DisposeProcessArray(gdat);
            }

            return null;
        }

        public bool EnsureAttached()
        {
            if (ProcessHandle != IntPtr.Zero)
            {
                try
                {
                    using (Process p = Process.GetProcessById(AttachedPid))
                    {
                        if (!p.HasExited && Signatures != null && Signatures.IsReady)
                        {
                            AttachFailure = AttachFailureReason.None;
                            DetectedUnsupportedExe = null;
                            return true;
                        }
                    }
                }
                catch
                {
                }
                Detach(false);
            }

            Process[] candidates = null;
            try
            {
                candidates = Process.GetProcessesByName("generalszh");
                if (candidates == null || candidates.Length == 0)
                {
                    string origExe = DetectOriginalExeProcess();
                    if (origExe != null)
                    {
                        AttachFailure = AttachFailureReason.OriginalExeDetected;
                        DetectedUnsupportedExe = origExe;
                    }
                    else
                    {
                        AttachFailure = AttachFailureReason.Waiting;
                        DetectedUnsupportedExe = null;
                    }
                    return false;
                }

                Process target = candidates[0];
                IntPtr hProc = NativeMethods.OpenProcess(
                    NativeMethods.PROCESS_VM_READ | NativeMethods.PROCESS_VM_WRITE | NativeMethods.PROCESS_VM_OPERATION | NativeMethods.PROCESS_QUERY_INFORMATION,
                    false,
                    target.Id);
                if (hProc == IntPtr.Zero)
                {
                    AttachFailure = AttachFailureReason.IncompatibleZhExe;
                    DetectedUnsupportedExe = "generalszh.exe";
                    return false;
                }

                try
                {
                    ProcessModule mainMod = target.MainModule;
                    uint modBase = (uint)mainMod.BaseAddress.ToInt32();
                    byte[] headerBytes = ReadBytesRaw(hProc, modBase, 0x1000);
                    if (headerBytes == null)
                    {
                        NativeMethods.CloseHandle(hProc);
                        AttachFailure = AttachFailureReason.IncompatibleZhExe;
                        DetectedUnsupportedExe = "generalszh.exe";
                        return false;
                    }

                    PeLayout pe = AobScanner.ParsePeHeader(headerBytes);
                    CodeSectionInfo textSec = default(CodeSectionInfo);
                    bool foundText = false;
                    for (int i = 0; i < pe.Sections.Count; i++)
                    {
                        if (pe.Sections[i].Name == ".text")
                        {
                            textSec = pe.Sections[i];
                            foundText = true;
                            break;
                        }
                    }
                    if (!foundText && pe.Sections.Count > 0)
                    {
                        textSec = pe.Sections[0];
                        foundText = true;
                    }
                    if (!foundText)
                    {
                        NativeMethods.CloseHandle(hProc);
                        AttachFailure = AttachFailureReason.IncompatibleZhExe;
                        DetectedUnsupportedExe = "generalszh.exe";
                        return false;
                    }

                    uint textVa = modBase + textSec.VirtualAddress;
                    int textSize = (int)Math.Max(textSec.VirtualSize, textSec.RawSize);
                    if (textSize <= 0 || textSize > 32 * 1024 * 1024)
                    {
                        NativeMethods.CloseHandle(hProc);
                        AttachFailure = AttachFailureReason.IncompatibleZhExe;
                        DetectedUnsupportedExe = "generalszh.exe";
                        return false;
                    }

                    byte[] codeBuf = ReadMemoryChunked(hProc, textVa, textSize);
                    SignatureSet sigs = SignatureDefinitions.ResolveFromBuffer(codeBuf, textVa);
                    if (!sigs.IsReady)
                    {
                        NativeMethods.CloseHandle(hProc);
                        AttachFailure = AttachFailureReason.IncompatibleZhExe;
                        DetectedUnsupportedExe = "generalszh.exe";
                        return false;
                    }

                    AttachedPid = target.Id;
                    ProcessHandle = hProc;
                    Signatures = sigs;
                    AttachFailure = AttachFailureReason.None;
                    DetectedUnsupportedExe = null;
                    InitPatchLists();
                    return true;
                }
                catch
                {
                    NativeMethods.CloseHandle(hProc);
                    AttachFailure = AttachFailureReason.IncompatibleZhExe;
                    DetectedUnsupportedExe = "generalszh.exe";
                    return false;
                }
            }
            finally
            {
                DisposeProcessArray(candidates);
            }
        }

        private void InitPatchLists()
        {
            _fastBuildPatches.Clear();
            _ammoPatches.Clear();
            _productionPatches.Clear();
            _revealPatches.Clear();
            _revealStealthPatches.Clear();

            // Read original instruction bytes for scoped code-cave & shroud trampolines
            uint dozer1Addr = Signatures.MatchDozerBuild;
            uint dozer2Addr = Signatures.MatchDozerBuild + 35;
            uint ammoAddr = Signatures.MatchWeaponAmmo;
            uint prodAddr = Signatures.MatchProduction + 33;

            uint flatShroudAddr = Signatures.MatchShroudFlatTerrain + 18;
            uint w3dFill1Addr = Signatures.MatchShroudW3DRenderCopy + 10;
            uint w3dFill1bAddr = Signatures.MatchShroudW3DRenderCopy + 19;
            uint w3dFill2Addr = Signatures.MatchShroudW3DRenderCopy + 28;
            uint statusCellAddr = Signatures.MatchShroudGetStatus;
            uint statusWorldAddr = Signatures.MatchShroudGetStatusWorld;
            uint partStatusAddr = Signatures.MatchShroudPartStatus + 26;
            uint radarDrawAddr = Signatures.MatchShroudRadarDraw + 14;
            uint stealthCalcAddr = Signatures.MatchStealthCalcLook + 45;
            uint stealthRadarAddr = Signatures.MatchStealthRadarRender + 20;

            byte[] origDozer1 = ReadBytesRaw(ProcessHandle, dozer1Addr, 10);
            byte[] origDozer2 = ReadBytesRaw(ProcessHandle, dozer2Addr, 8);
            byte[] origAmmo = ReadBytesRaw(ProcessHandle, ammoAddr, 8);
            byte[] origProd = ReadBytesRaw(ProcessHandle, prodAddr, 6);

            byte[] origFlat = ReadBytesRaw(ProcessHandle, flatShroudAddr, 1);
            byte[] origW3d1 = ReadBytesRaw(ProcessHandle, w3dFill1Addr, 5);
            byte[] origW3d1b = ReadBytesRaw(ProcessHandle, w3dFill1bAddr, 4);
            byte[] origW3d2 = ReadBytesRaw(ProcessHandle, w3dFill2Addr, 5);
            byte[] origStatusCell = ReadBytesRaw(ProcessHandle, statusCellAddr, 5);
            byte[] origStatusWorld = ReadBytesRaw(ProcessHandle, statusWorldAddr, 6);
            byte[] origPartStatus = ReadBytesRaw(ProcessHandle, partStatusAddr, 5);
            byte[] origRadarDraw = ReadBytesRaw(ProcessHandle, radarDrawAddr, 1);
            byte[] origStealthCalc = ReadBytesRaw(ProcessHandle, stealthCalcAddr, 1);
            byte[] origStealthRadar = ReadBytesRaw(ProcessHandle, stealthRadarAddr, 1);

            bool validScoped =
                origDozer1 != null && origDozer1[0] == 0xD9 && origDozer1[6] == 0xD8 &&
                origDozer2 != null && origDozer2[0] == 0xD8 && origDozer2[4] == 0x8B &&
                origAmmo != null && origAmmo[6] == 0x49 && origAmmo[7] == 0x48 &&
                origProd != null && origProd[0] == 0x0F && origProd[1] == 0x85;

            bool validShroud =
                origFlat != null && origFlat[0] == 0x74 &&
                origW3d1 != null && origW3d1[0] == 0x74 && origW3d1[1] == 0x10 &&
                origW3d1b != null && origW3d1b[0] == 0xC6 && origW3d1b[1] == 0x46 && origW3d1b[2] == 0x35 && origW3d1b[3] == 0x00 &&
                origW3d2 != null && origW3d2[0] == 0x8B && origW3d2[1] == 0x46 &&
                origStatusCell != null && origStatusCell[0] == 0x57 &&
                origStatusWorld != null && origStatusWorld[0] == 0x55 &&
                origPartStatus != null && origPartStatus[0] == 0x57 && origPartStatus[1] == 0x8B && origPartStatus[2] == 0x7C && origPartStatus[3] == 0x24 && origPartStatus[4] == 0x10 &&
                origRadarDraw != null && origRadarDraw[0] == 0x74 &&
                origStealthCalc != null && origStealthCalc[0] == 0x04 &&
                origStealthRadar != null && origStealthRadar[0] == 0x75 &&
                Signatures.MatchShroudW3DRelease > w3dFill2Addr;

            if (!validScoped || !validShroud)
            {
                return;
            }

            IntPtr mem = NativeMethods.VirtualAllocEx(
                ProcessHandle,
                IntPtr.Zero,
                new UIntPtr(CaveSize),
                NativeMethods.MEM_COMMIT | NativeMethods.MEM_RESERVE,
                NativeMethods.PAGE_EXECUTE_READWRITE);
            if (mem == IntPtr.Zero)
            {
                return;
            }

            _caveBase = unchecked((uint)mem.ToInt32());

            X86Emitter asm = new X86Emitter(_caveBase);
            // Offset 0x00: uint32 SelfOnlyFlag (1 = 仅自己, 0 = 全局)
            asm.EmitUInt32(_selfOnlyScope ? 1u : 0u);
            asm.Align(16);

            // Helper: Input EAX = Object*, Output ZF = 1 if cheat should apply, ZF = 0 if normal
            // Clobbers EAX only; preserves EBX/ECX/EDX/ESI/EDI/EBP/ESP
            asm.Mark("Helper");
            // cmp dword ptr [_caveBase], 0
            asm.EmitBytes(0x83, 0x3D);
            asm.EmitUInt32(_caveBase);
            asm.EmitByte(0x00);
            asm.EmitJzShort("RetYes");

            // test eax, eax -> jz RetNo
            asm.EmitBytes(0x85, 0xC0);
            asm.EmitJzShort("RetNo");

            // mov eax, [eax + ObjTeamOffset]
            asm.EmitBytes(0x8B, 0x80);
            asm.EmitUInt32(Signatures.ObjTeamOffset);
            asm.EmitBytes(0x85, 0xC0);
            asm.EmitJzShort("RetNo");

            // mov eax, [eax + TeamProtoOffset]
            asm.EmitBytes(0x8B, 0x40, Signatures.TeamProtoOffset);
            asm.EmitBytes(0x85, 0xC0);
            asm.EmitJzShort("RetNo");

            // mov eax, [eax + ProtoOwnerOffset]
            asm.EmitBytes(0x8B, 0x40, Signatures.ProtoOwnerOffset);
            asm.EmitBytes(0x85, 0xC0);
            asm.EmitJzShort("RetNo");

            // push edx; mov edx, [PtrThePlayerList]; test edx, edx; jz PopNo
            asm.EmitByte(0x52);
            asm.EmitBytes(0x8B, 0x15);
            asm.EmitUInt32(Signatures.PtrThePlayerList);
            asm.EmitBytes(0x85, 0xD2);
            asm.EmitJzShort("PopNo");

            // cmp eax, [edx + 0x0C] ; pop edx ; ret (pop & ret preserve EFLAGS)
            asm.EmitBytes(0x3B, 0x42, 0x0C);
            asm.EmitByte(0x5A);
            asm.EmitByte(0xC3);

            asm.Mark("RetYes");
            asm.EmitBytes(0x31, 0xC0, 0xC3); // xor eax, eax; ret (ZF=1)

            asm.Mark("RetNo");
            asm.EmitBytes(0x0C, 0x01, 0xC3); // or al, 1; ret (ZF=0)

            asm.Mark("PopNo");
            asm.EmitBytes(0x5A, 0x0C, 0x01, 0xC3); // pop edx; or al, 1; ret (ZF=0)

            // HelperIdx: Input EAX = playerIndex, Output ZF = 1 if local player's index
            asm.Align(16);
            asm.Mark("HelperIdx");
            asm.EmitByte(0x52); // push edx
            asm.EmitBytes(0x8B, 0x15);
            asm.EmitUInt32(Signatures.PtrThePlayerList);
            asm.EmitBytes(0x85, 0xD2);
            asm.EmitJzShort("IdxPopNo");
            asm.EmitBytes(0x8B, 0x52, 0x0C); // mov edx, [edx + 0x0C] (localPlayer)
            asm.EmitBytes(0x85, 0xD2);
            asm.EmitJzShort("IdxPopNo");
            asm.EmitBytes(0x3B, 0x42, 0x24); // cmp eax, [edx + 0x24] (Player::m_playerIndex)
            asm.EmitByte(0x5A); // pop edx
            asm.EmitByte(0xC3);
            asm.Mark("IdxPopNo");
            asm.EmitBytes(0x5A, 0x0C, 0x01, 0xC3);

            // Stub 1: DozerBuild_1 (+0, 10 bytes) -> return to +10
            asm.Align(16);
            uint stubDozer1Va = asm.CurrentVa;
            for (int i = 0; i < 6; i++) asm.EmitByte(origDozer1[i]); // fld [const100]
            asm.EmitBytes(0x8B, 0xC6); // mov eax, esi (building Object*)
            asm.EmitCallLabel("Helper");
            asm.EmitJzShort("Dozer1SkipFdiv");
            for (int i = 6; i < 10; i++) asm.EmitByte(origDozer1[i]); // fdiv [esp+14h]
            asm.Mark("Dozer1SkipFdiv");
            asm.EmitJmpAbs(dozer1Addr + 10);

            // Stub 2: DozerBuild_2 (+35, 8 bytes) -> return to +43
            asm.Align(16);
            uint stubDozer2Va = asm.CurrentVa;
            asm.EmitBytes(0x8B, 0xC6); // mov eax, esi
            asm.EmitCallLabel("Helper");
            asm.EmitJzShort("Dozer2SkipFdiv");
            for (int i = 0; i < 4; i++) asm.EmitByte(origDozer2[i]); // fdiv [esp+14h]
            asm.Mark("Dozer2SkipFdiv");
            for (int i = 4; i < 8; i++) asm.EmitByte(origDozer2[i]); // mov eax, [esp+10h]
            asm.EmitJmpAbs(dozer2Addr + 8);

            // Stub 3: WeaponAmmo (+0, 8 bytes) -> return to +8
            asm.Align(16);
            uint stubAmmoVa = asm.CurrentVa;
            asm.EmitBytes(0x8B, 0xC7); // mov eax, edi (sourceObj, may be null)
            asm.EmitCallLabel("Helper");
            asm.EmitJzShort("AmmoSkipDec");
            for (int i = 0; i < 8; i++) asm.EmitByte(origAmmo[i]); // mov ecx,[esi+30]; mov eax,[esi+14]; dec ecx; dec eax
            asm.EmitJmpAbs(ammoAddr + 8);
            asm.Mark("AmmoSkipDec");
            for (int i = 0; i < 7; i++) asm.EmitByte(origAmmo[i]); // mov ecx,[esi+30]; mov eax,[esi+14]; dec ecx
            asm.EmitBytes(0x85, 0xC0); // test eax, eax (set ZF for jne empty-clip check)
            asm.EmitJmpAbs(ammoAddr + 8);

            // Stub 4: Production (+33, 6 bytes: jne origTarget)
            asm.Align(16);
            uint stubProdVa = asm.CurrentVa;
            int prodRelTarget = BitConverter.ToInt32(origProd, 2);
            uint prodJneTarget = (uint)((int)(prodAddr + 6) + prodRelTarget);
            asm.EmitJzShort("ProdComplete"); // if test ah, 1 already yielded ZF=1
            asm.EmitByte(0x50); // push eax
            asm.EmitBytes(0x8B, 0xC3); // mov eax, ebx (producing structure Object*)
            asm.EmitCallLabel("Helper");
            asm.EmitByte(0x58); // pop eax (preserves ZF)
            asm.EmitJzShort("ProdComplete");
            asm.EmitJmpAbs(prodJneTarget);
            asm.Mark("ProdComplete");
            asm.EmitJmpAbs(prodAddr + 6);

            // Stub 5: Shroud_GetStatus (cell x, y) -> returns 0 (CLEAR) for localPlayer only
            asm.Align(16);
            uint stubShroudCellVa = asm.CurrentVa;
            asm.EmitBytes(0x8B, 0x44, 0x24, 0x04); // mov eax, [esp + 4] (playerIndex)
            asm.EmitCallLabel("HelperIdx");
            asm.EmitJzShort("CellClear");
            asm.EmitBytes(origStatusCell);
            asm.EmitJmpAbs(statusCellAddr + 5);
            asm.Mark("CellClear");
            asm.EmitBytes(0x31, 0xC0, 0xC2, 0x0C, 0x00); // xor eax, eax; ret 0x0C

            // Stub 6: Shroud_GetStatusWorld (Coord3D*) -> returns 0 (CLEAR) for localPlayer only
            asm.Align(16);
            uint stubShroudWorldVa = asm.CurrentVa;
            asm.EmitBytes(0x8B, 0x44, 0x24, 0x04); // mov eax, [esp + 4] (playerIndex)
            asm.EmitCallLabel("HelperIdx");
            asm.EmitJzShort("WorldClear");
            asm.EmitBytes(origStatusWorld);
            asm.EmitJmpAbs(statusWorldAddr + 6);
            asm.Mark("WorldClear");
            asm.EmitBytes(0x31, 0xC0, 0xC2, 0x08, 0x00); // xor eax, eax; ret 0x08

            // Stub 7: Shroud_PartObjStatus (PartitionData::getShroudStatus) -> returns 1 (OBJECTSHROUD_CLEAR) for localPlayer only
            asm.Align(16);
            uint stubPartStatusVa = asm.CurrentVa;
            asm.EmitBytes(0x8B, 0x44, 0x24, 0x0C); // mov eax, [esp + 0x0C] (playerIndex)
            asm.EmitCallLabel("HelperIdx");
            asm.EmitJzShort("PartStatusClear");
            asm.EmitBytes(origPartStatus);
            asm.EmitJmpAbs(partStatusAddr + 5);
            asm.Mark("PartStatusClear");
            asm.EmitBytes(0xB8, 0x01, 0x00, 0x00, 0x00, 0x5E, 0x59, 0xC2, 0x04, 0x00); // mov eax, 1; pop esi; pop ecx; ret 4

            byte[] caveBytes = asm.Build();
            if (!WriteCodeBytes(_caveBase, caveBytes))
            {
                NativeMethods.VirtualFreeEx(ProcessHandle, new IntPtr(unchecked((int)_caveBase)), UIntPtr.Zero, NativeMethods.MEM_RELEASE);
                _caveBase = 0;
                return;
            }

            _fastBuildPatches.Add(new CodePatch("DozerBuild_1", dozer1Addr, BuildJmpPatch(dozer1Addr, stubDozer1Va, 10), origDozer1));
            _fastBuildPatches.Add(new CodePatch("DozerBuild_2", dozer2Addr, BuildJmpPatch(dozer2Addr, stubDozer2Va, 8), origDozer2));
            _ammoPatches.Add(new CodePatch("WeaponAmmo_Dec", ammoAddr, BuildJmpPatch(ammoAddr, stubAmmoVa, 8), origAmmo));
            _productionPatches.Add(new CodePatch("Production_Jne", prodAddr, BuildJmpPatch(prodAddr, stubProdVa, 6), origProd));

            _revealPatches.Add(new CodePatch("Shroud_FlatTerrain", flatShroudAddr, new byte[] { 0xEB }, origFlat));
            _revealPatches.Add(new CodePatch("Shroud_W3DFillClear_1", w3dFill1Addr, new byte[] { 0x90, 0x90, 0xB2, 0xFF, 0x90 }, origW3d1));
            _revealPatches.Add(new CodePatch("Shroud_W3DFillClear_1b", w3dFill1bAddr, new byte[] { 0x90, 0x90, 0x90, 0x90 }, origW3d1b));
            _revealPatches.Add(new CodePatch("Shroud_W3DFillClear_2", w3dFill2Addr, BuildJmpPatch(w3dFill2Addr, Signatures.MatchShroudW3DRelease, 5), origW3d2));
            _revealPatches.Add(new CodePatch("Shroud_RadarDraw", radarDrawAddr, new byte[] { 0xEB }, origRadarDraw));
            _revealPatches.Add(new CodePatch("Shroud_GetStatus", statusCellAddr, BuildJmpPatch(statusCellAddr, stubShroudCellVa, 5), origStatusCell));
            _revealPatches.Add(new CodePatch("Shroud_GetStatusWorld", statusWorldAddr, BuildJmpPatch(statusWorldAddr, stubShroudWorldVa, 6), origStatusWorld));
            _revealPatches.Add(new CodePatch("Shroud_PartObjStatus", partStatusAddr, BuildJmpPatch(partStatusAddr, stubPartStatusVa, 5), origPartStatus));

            // Stealth reveal on 3D map (return STEALTHLOOK_VISIBLE_FRIENDLY=1 instead of INVISIBLE=5) & minimap radar
            _revealStealthPatches.Add(new CodePatch("Stealth_CalcLook", stealthCalcAddr, new byte[] { 0x00 }, origStealthCalc));
            _revealStealthPatches.Add(new CodePatch("Stealth_RadarRender", stealthRadarAddr, new byte[] { 0xEB }, origStealthRadar));
        }

        private static byte[] BuildJmpPatch(uint srcVa, uint dstVa, int totalLen)
        {
            byte[] patch = new byte[totalLen];
            patch[0] = 0xE9;
            int rel = unchecked((int)((long)dstVa - (long)(srcVa + 5)));
            byte[] rb = BitConverter.GetBytes(rel);
            Buffer.BlockCopy(rb, 0, patch, 1, 4);
            for (int i = 5; i < totalLen; i++) patch[i] = 0x90;
            return patch;
        }

        private void SyncScopeFlagToGame()
        {
            if (IsAttached && _caveBase != 0)
            {
                WriteUInt32(_caveBase, _selfOnlyScope ? 1u : 0u);
            }
        }

        public void Detach(bool restorePatches)
        {
            if (restorePatches && ProcessHandle != IntPtr.Zero)
            {
                try { RestoreAll(false); } catch { }
            }

            if (restorePatches && ProcessHandle != IntPtr.Zero && _caveBase != 0)
            {
                try
                {
                    NativeMethods.VirtualFreeEx(
                        ProcessHandle,
                        new IntPtr(unchecked((int)_caveBase)),
                        UIntPtr.Zero,
                        NativeMethods.MEM_RELEASE);
                }
                catch
                {
                }
            }
            _caveBase = 0;

            _invincibleObjects.Clear();
            _ammoObjects.Clear();
            _fastBuildPatches.Clear();
            _ammoPatches.Clear();
            _productionPatches.Clear();
            _revealPatches.Clear();
            _revealStealthPatches.Clear();

            FastBuildEnabled = false;
            AmmoPatchEnabled = false;
            ProductionPatchEnabled = false;
            RevealMapEnabled = false;
            RevealStealthEnabled = false;
            LockEnergy = false;

            if (ProcessHandle != IntPtr.Zero)
            {
                NativeMethods.CloseHandle(ProcessHandle);
                ProcessHandle = IntPtr.Zero;
            }
            AttachedPid = 0;
            Signatures = null;
        }

        public void RestoreAll(bool clearLocksOnly)
        {
            if (!clearLocksOnly)
            {
                SetFastBuild(false);
                SetAmmoPatch(false);
                SetProductionPatch(false);
                SetRevealMap(false);
                SetRevealStealth(false);
            }
            LockEnergy = false;
            ClearTrackedObjects();
        }

        public void ClearTrackedObjects()
        {
            if (IsAttached)
            {
                foreach (KeyValuePair<uint, uint> kv in _invincibleObjects)
                {
                    uint objPtr = kv.Key;
                    uint objId = kv.Value;
                    uint curId;
                    if (TryReadUInt32(objPtr + 0x64, out curId) && curId == objId)
                    {
                        uint bodyPtr;
                        if (TryReadUInt32(objPtr + 0x174, out bodyPtr) && IsValidUserPtr(bodyPtr))
                        {
                            WriteBytesProtected(bodyPtr + 0x87, new byte[] { 0 });
                        }
                    }
                }
            }
            _invincibleObjects.Clear();
            _ammoObjects.Clear();
        }

        public bool IsGameForeground()
        {
            if (AttachedPid <= 0) return false;
            IntPtr fg = NativeMethods.GetForegroundWindow();
            if (fg == IntPtr.Zero) return false;
            uint fgPid;
            NativeMethods.GetWindowThreadProcessId(fg, out fgPid);
            return fgPid == (uint)AttachedPid;
        }

        public bool TryGetLocalPlayer(out uint localPlayer)
        {
            localPlayer = 0;
            if (!IsAttached) return false;
            uint playerList;
            if (!TryReadUInt32(Signatures.PtrThePlayerList, out playerList) || !IsValidUserPtr(playerList))
            {
                return false;
            }
            if (!TryReadUInt32(playerList + 0x0C, out localPlayer) || !IsValidUserPtr(localPlayer))
            {
                localPlayer = 0;
                return false;
            }
            return true;
        }

        public bool TryReadPlayerStats(out uint money, out int prod, out int cons, out int rankLevel, out int sciencePts, out int selectedCount)
        {
            money = 0;
            prod = 0;
            cons = 0;
            rankLevel = 0;
            sciencePts = 0;
            selectedCount = 0;

            uint player;
            if (!TryGetLocalPlayer(out player))
            {
                return false;
            }

            TryReadUInt32(player + 0x38, out money);
            TryReadInt32(player + 0x1DC, out prod);
            TryReadInt32(player + 0x1E0, out cons);
            TryReadInt32(player + 0x2E0, out rankLevel);
            TryReadInt32(player + 0x2E8, out sciencePts);

            List<uint> sel = GetSelectedObjects();
            selectedCount = sel.Count;
            return true;
        }

        public List<uint> GetSelectedObjects()
        {
            List<uint> result = new List<uint>();
            if (!IsAttached) return result;

            uint inGameUI;
            if (!TryReadUInt32(Signatures.PtrTheInGameUI, out inGameUI) || !IsValidUserPtr(inGameUI))
            {
                return result;
            }
            uint listHead;
            if (!TryReadUInt32(inGameUI + 0x18, out listHead) || !IsValidUserPtr(listHead))
            {
                return result;
            }
            uint node;
            if (!TryReadUInt32(listHead, out node) || !IsValidUserPtr(node))
            {
                return result;
            }

            int safety = 0;
            while (node != 0 && node != listHead && safety < 512)
            {
                safety++;
                uint drawable;
                if (TryReadUInt32(node + 8, out drawable) && IsValidUserPtr(drawable))
                {
                    uint obj;
                    if (TryReadUInt32(drawable + 0x88, out obj) && IsValidUserPtr(obj))
                    {
                        if (!result.Contains(obj))
                        {
                            result.Add(obj);
                        }
                    }
                }
                uint nextNode;
                if (!TryReadUInt32(node, out nextNode) || !IsValidUserPtr(nextNode))
                {
                    break;
                }
                node = nextNode;
            }
            return result;
        }

        public int StrengthenSelected(bool invincible, bool ammo, bool fastRank)
        {
            List<uint> objs = GetSelectedObjects();
            for (int i = 0; i < objs.Count; i++)
            {
                uint objPtr = objs[i];
                uint objId;
                if (!TryReadUInt32(objPtr + 0x64, out objId) || objId == 0)
                {
                    continue;
                }
                if (invincible)
                {
                    _invincibleObjects[objPtr] = objId;
                    ApplyInvincibleToObject(objPtr);
                }
                if (ammo)
                {
                    _ammoObjects[objPtr] = objId;
                    ApplyAmmoToObject(objPtr);
                }
                if (fastRank)
                {
                    ApplyFastRankToObject(objPtr);
                }
            }
            return objs.Count;
        }

        public int WeakenSelected()
        {
            List<uint> objs = GetSelectedObjects();
            for (int i = 0; i < objs.Count; i++)
            {
                uint objPtr = objs[i];
                _invincibleObjects.Remove(objPtr);
                _ammoObjects.Remove(objPtr);

                uint bodyPtr;
                if (TryReadUInt32(objPtr + 0x174, out bodyPtr) && IsValidUserPtr(bodyPtr))
                {
                    WriteBytesProtected(bodyPtr + 0x87, new byte[] { 0 });
                    WriteFloat(bodyPtr + 0x08, 1.0f);
                }
            }
            return objs.Count;
        }

        public bool SetMaxGeneralSkillPoints()
        {
            uint player;
            if (!TryGetLocalPlayer(out player)) return false;
            return WriteInt32(player + 0x2E4, 999999);
        }

        public bool AddGeneralPurchasePoints(int delta)
        {
            uint player;
            if (!TryGetLocalPlayer(out player)) return false;
            int cur;
            if (!TryReadInt32(player + 0x2E8, out cur)) return false;
            int next = cur + delta;
            if (next < delta) next = delta;
            if (next > 99) next = 99;
            return WriteInt32(player + 0x2E8, next);
        }

        public bool AddMoney(uint amount)
        {
            uint player;
            if (!TryGetLocalPlayer(out player)) return false;
            uint cur;
            if (!TryReadUInt32(player + 0x38, out cur)) return false;
            ulong next = (ulong)cur + (ulong)amount;
            if (next > 2000000000UL) next = 2000000000UL;
            return WriteUInt32(player + 0x38, (uint)next);
        }

        public bool ApplyGeneralCombo()
        {
            uint player;
            if (!TryGetLocalPlayer(out player)) return false;
            LockEnergy = true;
            AddMoney(DefaultGrantMoney);
            ApplyInfiniteEnergy(player);
            WriteInt32(player + 0x2E4, 999999);
            int curPts;
            if (TryReadInt32(player + 0x2E8, out curPts))
            {
                int nextPts = curPts < 25 ? 25 : Math.Min(curPts + 25, 99);
                WriteInt32(player + 0x2E8, nextPts);
            }
            return true;
        }

        public bool SetFastBuild(bool enable)
        {
            if (!IsAttached || _fastBuildPatches.Count == 0)
            {
                FastBuildEnabled = false;
                return false;
            }
            SyncScopeFlagToGame();
            if (ApplyPatchList(_fastBuildPatches, enable))
            {
                FastBuildEnabled = enable;
                return true;
            }
            return false;
        }

        public bool SetAmmoPatch(bool enable)
        {
            if (!IsAttached || _ammoPatches.Count == 0)
            {
                AmmoPatchEnabled = false;
                return false;
            }
            SyncScopeFlagToGame();
            if (ApplyPatchList(_ammoPatches, enable))
            {
                AmmoPatchEnabled = enable;
                return true;
            }
            return false;
        }

        public bool SetProductionPatch(bool enable)
        {
            if (!IsAttached || _productionPatches.Count == 0)
            {
                ProductionPatchEnabled = false;
                return false;
            }
            SyncScopeFlagToGame();
            if (ApplyPatchList(_productionPatches, enable))
            {
                ProductionPatchEnabled = enable;
                return true;
            }
            return false;
        }

        public bool SetRevealMap(bool enable)
        {
            if (!IsAttached || _revealPatches.Count == 0)
            {
                RevealMapEnabled = false;
                return false;
            }
            bool ok = ApplyPatchList(_revealPatches, enable);
            if (ok)
            {
                RevealMapEnabled = enable;
                return true;
            }
            return false;
        }

        public bool SetRevealStealth(bool enable)
        {
            if (!IsAttached || _revealStealthPatches.Count == 0)
            {
                RevealStealthEnabled = false;
                return false;
            }
            bool ok = ApplyPatchList(_revealStealthPatches, enable);
            if (ok)
            {
                RevealStealthEnabled = enable;
                return true;
            }
            return false;
        }

        public void TickMaintenance()
        {
            if (!IsAttached) return;

            uint player;
            if (TryGetLocalPlayer(out player))
            {
                if (LockEnergy)
                {
                    ApplyInfiniteEnergy(player);
                }
            }

            if (_invincibleObjects.Count > 0)
            {
                List<uint> deadKeys = null;
                foreach (KeyValuePair<uint, uint> kv in _invincibleObjects)
                {
                    uint objPtr = kv.Key;
                    uint objId = kv.Value;
                    uint curId;
                    if (!TryReadUInt32(objPtr + 0x64, out curId) || curId != objId)
                    {
                        if (deadKeys == null) deadKeys = new List<uint>();
                        deadKeys.Add(objPtr);
                        continue;
                    }
                    ApplyInvincibleToObject(objPtr);
                }
                if (deadKeys != null)
                {
                    for (int i = 0; i < deadKeys.Count; i++)
                    {
                        _invincibleObjects.Remove(deadKeys[i]);
                    }
                }
            }

            if (_ammoObjects.Count > 0)
            {
                List<uint> deadKeys = null;
                foreach (KeyValuePair<uint, uint> kv in _ammoObjects)
                {
                    uint objPtr = kv.Key;
                    uint objId = kv.Value;
                    uint curId;
                    if (!TryReadUInt32(objPtr + 0x64, out curId) || curId != objId)
                    {
                        if (deadKeys == null) deadKeys = new List<uint>();
                        deadKeys.Add(objPtr);
                        continue;
                    }
                    ApplyAmmoToObject(objPtr);
                }
                if (deadKeys != null)
                {
                    for (int i = 0; i < deadKeys.Count; i++)
                    {
                        _ammoObjects.Remove(deadKeys[i]);
                    }
                }
            }
        }

        private void ApplyInfiniteEnergy(uint player)
        {
            int cons;
            if (!TryReadInt32(player + 0x1E0, out cons))
            {
                cons = 0;
            }
            int targetProd = Math.Max(cons + 9999, 9999);
            WriteInt32(player + 0x1DC, targetProd);
            WriteUInt32(player + 0x1E4, 0);
        }

        private void ApplyInvincibleToObject(uint objPtr)
        {
            uint bodyPtr;
            if (!TryReadUInt32(objPtr + 0x174, out bodyPtr) || !IsValidUserPtr(bodyPtr))
            {
                return;
            }
            float maxHp;
            if (!TryReadFloat(bodyPtr + 0x10, out maxHp) || maxHp <= 0.0f || maxHp > 1e8f)
            {
                return;
            }
            WriteBytesProtected(bodyPtr + 0x87, new byte[] { 1 });
            WriteFloat(bodyPtr + 0x08, maxHp);
            WriteFloat(bodyPtr + 0x18, 0.0f);
        }

        private void ApplyAmmoToObject(uint objPtr)
        {
            for (uint slot = 0; slot < 3; slot++)
            {
                uint wpnPtr;
                if (!TryReadUInt32(objPtr + 0x208 + slot * 4, out wpnPtr) || !IsValidUserPtr(wpnPtr))
                {
                    continue;
                }
                uint tmplPtr;
                if (TryReadUInt32(wpnPtr + 0x08, out tmplPtr) && IsValidUserPtr(tmplPtr))
                {
                    int clipSize;
                    if (TryReadInt32(tmplPtr + 0x164, out clipSize) && clipSize > 0 && clipSize < 10000)
                    {
                        WriteUInt32(wpnPtr + 0x14, (uint)clipSize);
                    }
                }
                WriteUInt32(wpnPtr + 0x18, 0);
            }
        }

        private void ApplyFastRankToObject(uint objPtr)
        {
            uint expPtr;
            if (!TryReadUInt32(objPtr + 0x18C, out expPtr) || !IsValidUserPtr(expPtr))
            {
                return;
            }
            byte[] trainableBuf = ReadBytesRaw(ProcessHandle, expPtr + 0x1C, 1);
            if (trainableBuf == null || trainableBuf[0] == 0)
            {
                return;
            }
            int curLevel;
            if (TryReadInt32(expPtr + 0x0C, out curLevel) && curLevel < 3)
            {
                WriteInt32(expPtr + 0x10, 500000);
            }
        }

        private bool ApplyPatchList(List<CodePatch> patches, bool enable)
        {
            for (int i = 0; i < patches.Count; i++)
            {
                CodePatch p = patches[i];
                if (enable)
                {
                    if (p.OriginalBytes == null)
                    {
                        p.OriginalBytes = ReadBytesRaw(ProcessHandle, p.Address, p.PatchedBytes.Length);
                        if (p.OriginalBytes == null) return false;
                    }
                    if (!p.Applied)
                    {
                        if (!WriteCodeBytes(p.Address, p.PatchedBytes)) return false;
                        p.Applied = true;
                    }
                }
                else
                {
                    if (p.Applied && p.OriginalBytes != null)
                    {
                        WriteCodeBytes(p.Address, p.OriginalBytes);
                        p.Applied = false;
                    }
                }
            }
            return true;
        }

        private bool WriteCodeBytes(uint address, byte[] data)
        {
            if (ProcessHandle == IntPtr.Zero || data == null || data.Length == 0) return false;
            IntPtr ptr = new IntPtr(unchecked((int)address));
            UIntPtr sz = new UIntPtr((uint)data.Length);
            uint oldProt;
            if (!NativeMethods.VirtualProtectEx(ProcessHandle, ptr, sz, NativeMethods.PAGE_EXECUTE_READWRITE, out oldProt))
            {
                return false;
            }
            int written;
            bool ok = NativeMethods.WriteProcessMemory(ProcessHandle, ptr, data, data.Length, out written) && written == data.Length;
            NativeMethods.FlushInstructionCache(ProcessHandle, ptr, sz);
            uint dummy;
            NativeMethods.VirtualProtectEx(ProcessHandle, ptr, sz, oldProt, out dummy);
            return ok;
        }

        private bool WriteBytesProtected(uint address, byte[] data)
        {
            if (ProcessHandle == IntPtr.Zero || data == null || data.Length == 0) return false;
            IntPtr ptr = new IntPtr(unchecked((int)address));
            int written;
            if (NativeMethods.WriteProcessMemory(ProcessHandle, ptr, data, data.Length, out written) && written == data.Length)
            {
                return true;
            }
            return WriteCodeBytes(address, data);
        }

        private static bool IsValidUserPtr(uint addr)
        {
            return addr >= 0x10000 && addr < 0x7FFF0000;
        }

        private static byte[] ReadBytesRaw(IntPtr hProc, uint address, int length)
        {
            byte[] buf = new byte[length];
            int read;
            if (NativeMethods.ReadProcessMemory(hProc, new IntPtr(unchecked((int)address)), buf, length, out read) && read == length)
            {
                return buf;
            }
            return null;
        }

        private static byte[] ReadMemoryChunked(IntPtr hProc, uint address, int totalSize)
        {
            byte[] result = new byte[totalSize];
            const int chunk = 0x10000;
            byte[] tmp = new byte[chunk];
            int offset = 0;
            while (offset < totalSize)
            {
                int toRead = Math.Min(chunk, totalSize - offset);
                int read;
                if (NativeMethods.ReadProcessMemory(hProc, new IntPtr(unchecked((int)(address + (uint)offset))), tmp, toRead, out read) && read > 0)
                {
                    Buffer.BlockCopy(tmp, 0, result, offset, read);
                }
                offset += toRead;
            }
            return result;
        }

        private bool TryReadUInt32(uint address, out uint value)
        {
            value = 0;
            byte[] buf = ReadBytesRaw(ProcessHandle, address, 4);
            if (buf == null) return false;
            value = BitConverter.ToUInt32(buf, 0);
            return true;
        }

        private bool TryReadInt32(uint address, out int value)
        {
            value = 0;
            byte[] buf = ReadBytesRaw(ProcessHandle, address, 4);
            if (buf == null) return false;
            value = BitConverter.ToInt32(buf, 0);
            return true;
        }

        private bool TryReadFloat(uint address, out float value)
        {
            value = 0.0f;
            byte[] buf = ReadBytesRaw(ProcessHandle, address, 4);
            if (buf == null) return false;
            value = BitConverter.ToSingle(buf, 0);
            return true;
        }

        private bool WriteUInt32(uint address, uint value)
        {
            return WriteBytesProtected(address, BitConverter.GetBytes(value));
        }

        private bool WriteInt32(uint address, int value)
        {
            return WriteBytesProtected(address, BitConverter.GetBytes(value));
        }

        private bool WriteFloat(uint address, float value)
        {
            return WriteBytesProtected(address, BitConverter.GetBytes(value));
        }

        public void Dispose()
        {
            Detach(true);
        }
    }

    internal sealed class SoundFeedback : IDisposable
    {
        private struct ToneSegment
        {
            public double FreqHz;
            public int DurationMs;
            public double Amplitude;
            public double Decay;

            public ToneSegment(double freqHz, int durationMs, double amplitude, double decay)
            {
                FreqHz = freqHz;
                DurationMs = durationMs;
                Amplitude = amplitude;
                Decay = decay;
            }
        }

        private MemoryStream _enableStream;
        private MemoryStream _disableStream;
        private MemoryStream _warnStream;

        private SoundPlayer _enablePlayer;
        private SoundPlayer _disablePlayer;
        private SoundPlayer _warnPlayer;

        public bool Enabled { get; set; }

        public SoundFeedback()
        {
            Enabled = true;
            try
            {
                TryLoadSystemChime(out _enableStream, out _enablePlayer);

                InitPlayer(
                    new ToneSegment[]
                    {
                        new ToneSegment(784.0, 65, 0.36, 6.0),
                        new ToneSegment(523.25, 125, 0.36, 5.5)
                    },
                    out _disableStream,
                    out _disablePlayer);

                InitPlayer(
                    new ToneSegment[]
                    {
                        new ToneSegment(280.0, 85, 0.28, 7.0)
                    },
                    out _warnStream,
                    out _warnPlayer);
            }
            catch
            {
            }
        }

        private static bool TryLoadSystemChime(out MemoryStream stream, out SoundPlayer player)
        {
            stream = null;
            player = null;
            try
            {
                string mediaDir = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.Windows),
                    "Media");
                string[] candidates = new string[]
                {
                    "Windows Background.wav",
                    "Windows Ding.wav",
                    "ding.wav"
                };

                for (int i = 0; i < candidates.Length; i++)
                {
                    string path = Path.Combine(mediaDir, candidates[i]);
                    if (!File.Exists(path)) continue;

                    byte[] bytes = File.ReadAllBytes(path);
                    MemoryStream ms = new MemoryStream(bytes);
                    SoundPlayer sp = new SoundPlayer(ms);
                    sp.Load();
                    stream = ms;
                    player = sp;
                    return true;
                }
            }
            catch
            {
                DisposePlayer(ref player, ref stream);
            }
            return false;
        }

        private static void InitPlayer(ToneSegment[] segments, out MemoryStream stream, out SoundPlayer player)
        {
            byte[] wav = BuildWaveBytes(segments);
            stream = new MemoryStream(wav);
            player = new SoundPlayer(stream);
            player.Load();
        }

        private static byte[] BuildWaveBytes(ToneSegment[] segments)
        {
            const int sampleRate = 44100;
            const int channels = 1;
            const int bitsPerSample = 16;

            int totalSamples = 0;
            for (int i = 0; i < segments.Length; i++)
            {
                totalSamples += (sampleRate * segments[i].DurationMs) / 1000;
            }

            int dataBytes = totalSamples * 2;
            byte[] wav = new byte[44 + dataBytes];

            using (MemoryStream ms = new MemoryStream(wav))
            using (BinaryWriter bw = new BinaryWriter(ms))
            {
                bw.Write(Encoding.ASCII.GetBytes("RIFF"));
                bw.Write(36 + dataBytes);
                bw.Write(Encoding.ASCII.GetBytes("WAVE"));
                bw.Write(Encoding.ASCII.GetBytes("fmt "));
                bw.Write(16);
                bw.Write((short)1);
                bw.Write((short)channels);
                bw.Write(sampleRate);
                bw.Write(sampleRate * channels * (bitsPerSample / 8));
                bw.Write((short)(channels * (bitsPerSample / 8)));
                bw.Write((short)bitsPerSample);
                bw.Write(Encoding.ASCII.GetBytes("data"));
                bw.Write(dataBytes);

                int fadeInSamples = (sampleRate * 4) / 1000;
                int fadeOutSamples = (sampleRate * 6) / 1000;

                for (int i = 0; i < segments.Length; i++)
                {
                    ToneSegment seg = segments[i];
                    int count = (sampleRate * seg.DurationMs) / 1000;
                    for (int n = 0; n < count; n++)
                    {
                        short sampleValue = 0;
                        if (seg.FreqHz > 0.0 && seg.Amplitude > 0.0)
                        {
                            double t = (double)n / sampleRate;
                            double progress = (double)n / Math.Max(1, count);
                            double env = Math.Exp(-seg.Decay * progress);
                            if (n < fadeInSamples)
                            {
                                env *= (double)n / fadeInSamples;
                            }
                            if (count - n < fadeOutSamples)
                            {
                                env *= (double)(count - n) / fadeOutSamples;
                            }

                            double twoPiFt = 2.0 * Math.PI * seg.FreqHz * t;
                            double wave = Math.Sin(twoPiFt)
                                + 0.18 * Math.Sin(2.0 * twoPiFt)
                                + 0.06 * Math.Sin(3.0 * twoPiFt);
                            wave /= 1.24;

                            double scaled = wave * seg.Amplitude * env * 32767.0;
                            if (scaled > 32767.0) scaled = 32767.0;
                            if (scaled < -32768.0) scaled = -32768.0;
                            sampleValue = (short)scaled;
                        }
                        bw.Write(sampleValue);
                    }
                }
            }

            return wav;
        }

        public void PlayEnable()
        {
            PlayChime();
        }

        public void PlayWeaken()
        {
            PlayChime();
        }

        public void PlayDisable()
        {
            PlaySafe(_disablePlayer);
        }

        public void PlayWarn()
        {
            PlaySafe(_warnPlayer);
        }

        private void PlayChime()
        {
            if (!Enabled) return;
            try
            {
                if (_enablePlayer != null)
                {
                    _enablePlayer.Play();
                }
                else
                {
                    SystemSounds.Beep.Play();
                }
            }
            catch
            {
            }
        }

        private void PlaySafe(SoundPlayer player)
        {
            if (!Enabled || player == null) return;
            try
            {
                player.Play();
            }
            catch
            {
            }
        }

        public void Dispose()
        {
            DisposePlayer(ref _enablePlayer, ref _enableStream);
            DisposePlayer(ref _disablePlayer, ref _disableStream);
            DisposePlayer(ref _warnPlayer, ref _warnStream);
        }

        private static void DisposePlayer(ref SoundPlayer player, ref MemoryStream stream)
        {
            if (player != null)
            {
                try { player.Stop(); } catch { }
                try { player.Dispose(); } catch { }
                player = null;
            }
            if (stream != null)
            {
                try { stream.Dispose(); } catch { }
                stream = null;
            }
        }
    }

    internal enum ThemeMode
    {
        Dark = 0,
        Light = 1,
        FollowSystem = 2
    }

    internal sealed class ThemePalette
    {
        public bool IsDark;
        public Color WinBg;
        public Color WinBorder;
        public Color Titlebar;
        public Color Surface;
        public Color ModuleHeader;
        public Color Surface2;
        public Color SurfaceHover;
        public Color Border;
        public Color BorderStrong;
        public Color Text;
        public Color TextMuted;
        public Color TextDim;
        public Color KeyBg;
        public Color KeyBorder;

        public Color AccentBlue;
        public Color AccentAmber;
        public Color AccentEmerald;

        public Color BlueBg;
        public Color BlueBgHover;
        public Color BlueBorder;
        public Color BlueText;

        public Color RedBg;
        public Color RedBgHover;
        public Color RedBorder;
        public Color RedText;

        public Color GoldText;

        public Color GreenBg;
        public Color GreenBorder;
        public Color GreenText;

        public Color AmberBg;
        public Color AmberBorder;
        public Color AmberText;

        public Color SwitchOff;
        public Color SwitchOn;
        public Color SwitchKnob;

        public Color SegBg;
        public Color TopGradStart;
        public Color TopGradMid;
        public Color TopGradEnd;

        public static bool SystemPrefersLight()
        {
            try
            {
                object val = Registry.GetValue(
                    @"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize",
                    "AppsUseLightTheme",
                    1);
                if (val is int)
                {
                    return ((int)val) != 0;
                }
            }
            catch
            {
            }
            return false;
        }

        public static ThemePalette Create(ThemeMode mode)
        {
            bool useDark;
            if (mode == ThemeMode.Dark) useDark = true;
            else if (mode == ThemeMode.Light) useDark = false;
            else useDark = !SystemPrefersLight();

            return useDark ? CreateDark() : CreateLight();
        }

        public static ThemePalette CreateDark()
        {
            ThemePalette p = new ThemePalette();
            p.IsDark = true;
            p.WinBg = Color.FromArgb(10, 14, 22);
            p.WinBorder = Color.FromArgb(52, 65, 86);
            p.Titlebar = Color.FromArgb(15, 21, 32);
            p.Surface = Color.FromArgb(20, 28, 40);
            p.ModuleHeader = Color.FromArgb(24, 34, 49);
            p.Surface2 = Color.FromArgb(27, 38, 54);
            p.SurfaceHover = Color.FromArgb(36, 50, 71);
            p.Border = Color.FromArgb(42, 54, 72);
            p.BorderStrong = Color.FromArgb(62, 78, 102);
            p.Text = Color.FromArgb(241, 245, 249);
            p.TextMuted = Color.FromArgb(148, 163, 184);
            p.TextDim = Color.FromArgb(124, 140, 163);
            p.KeyBg = Color.FromArgb(11, 16, 24);
            p.KeyBorder = Color.FromArgb(68, 82, 104);

            p.AccentBlue = Color.FromArgb(56, 189, 248);
            p.AccentAmber = Color.FromArgb(245, 158, 11);
            p.AccentEmerald = Color.FromArgb(16, 185, 129);

            p.BlueBg = Color.FromArgb(21, 44, 66);
            p.BlueBgHover = Color.FromArgb(27, 58, 86);
            p.BlueBorder = Color.FromArgb(46, 114, 158);
            p.BlueText = Color.FromArgb(125, 211, 252);

            p.RedBg = Color.FromArgb(52, 24, 38);
            p.RedBgHover = Color.FromArgb(68, 30, 48);
            p.RedBorder = Color.FromArgb(142, 52, 76);
            p.RedText = Color.FromArgb(253, 164, 175);

            p.GoldText = Color.FromArgb(252, 211, 77);

            p.GreenBg = Color.FromArgb(18, 48, 44);
            p.GreenBorder = Color.FromArgb(32, 110, 86);
            p.GreenText = Color.FromArgb(110, 231, 183);

            p.AmberBg = Color.FromArgb(52, 40, 20);
            p.AmberBorder = Color.FromArgb(132, 94, 28);
            p.AmberText = Color.FromArgb(252, 211, 77);

            p.SwitchOff = Color.FromArgb(44, 56, 75);
            p.SwitchOn = Color.FromArgb(14, 165, 233);
            p.SwitchKnob = Color.FromArgb(248, 250, 252);

            p.SegBg = Color.FromArgb(12, 18, 27);
            p.TopGradStart = Color.FromArgb(56, 189, 248);
            p.TopGradMid = Color.FromArgb(14, 165, 233);
            p.TopGradEnd = Color.FromArgb(245, 158, 11);
            return p;
        }

        public static ThemePalette CreateLight()
        {
            ThemePalette p = new ThemePalette();
            p.IsDark = false;
            p.WinBg = Color.FromArgb(233, 239, 246);
            p.WinBorder = Color.FromArgb(198, 208, 222);
            p.Titlebar = Color.FromArgb(255, 255, 255);
            p.Surface = Color.FromArgb(255, 255, 255);
            p.ModuleHeader = Color.FromArgb(246, 248, 252);
            p.Surface2 = Color.FromArgb(241, 245, 250);
            p.SurfaceHover = Color.FromArgb(230, 239, 250);
            p.Border = Color.FromArgb(218, 225, 234);
            p.BorderStrong = Color.FromArgb(196, 206, 220);
            p.Text = Color.FromArgb(15, 23, 42);
            p.TextMuted = Color.FromArgb(71, 85, 105);
            p.TextDim = Color.FromArgb(100, 116, 139);
            p.KeyBg = Color.FromArgb(241, 245, 249);
            p.KeyBorder = Color.FromArgb(196, 206, 220);

            p.AccentBlue = Color.FromArgb(37, 99, 235);
            p.AccentAmber = Color.FromArgb(217, 119, 6);
            p.AccentEmerald = Color.FromArgb(5, 150, 105);

            p.BlueBg = Color.FromArgb(239, 246, 255);
            p.BlueBgHover = Color.FromArgb(219, 234, 254);
            p.BlueBorder = Color.FromArgb(164, 198, 246);
            p.BlueText = Color.FromArgb(29, 78, 216);

            p.RedBg = Color.FromArgb(255, 241, 242);
            p.RedBgHover = Color.FromArgb(255, 228, 230);
            p.RedBorder = Color.FromArgb(245, 178, 192);
            p.RedText = Color.FromArgb(190, 18, 60);

            p.GoldText = Color.FromArgb(180, 83, 9);

            p.GreenBg = Color.FromArgb(236, 253, 245);
            p.GreenBorder = Color.FromArgb(156, 224, 196);
            p.GreenText = Color.FromArgb(4, 120, 87);

            p.AmberBg = Color.FromArgb(255, 251, 235);
            p.AmberBorder = Color.FromArgb(244, 206, 132);
            p.AmberText = Color.FromArgb(180, 83, 9);

            p.SwitchOff = Color.FromArgb(203, 213, 225);
            p.SwitchOn = Color.FromArgb(37, 99, 235);
            p.SwitchKnob = Color.FromArgb(255, 255, 255);

            p.SegBg = Color.FromArgb(226, 232, 240);
            p.TopGradStart = Color.FromArgb(37, 99, 235);
            p.TopGradMid = Color.FromArgb(14, 165, 233);
            p.TopGradEnd = Color.FromArgb(14, 165, 233);
            return p;
        }
    }

    internal static class UiText
    {
#if LANG_EN
        public const string UiFontName = "Segoe UI";
        public const string MainWindowTitle = "Zero Hour · Community Trainer";
        public const string DefaultFooterMsg = "Single-player Campaign / Skirmish only (Online causes CRC mismatch)";

        public static readonly string[] ThemeItems = new string[] { "Dark", "Light", "System" };
        public static readonly string[] ScopeItems = new string[] { "Self", "All" };
        public static readonly string[] GenComboTags = new string[] { "+200M Cash", "Inf. Power", "5-Star Gen", "+25 Points" };

        public const string CardUnitTitle = "Unit Mods";
        public const string CardUnitSub = "Left-Click / Box Select";
        public const string BtnClearTrackedFmt = "Tracked {0} · Clear";
        public const string MsgNeedAttach = "Failed: generalszh.exe not attached.";
        public const string MsgClearedTracked = "Cleared single-unit boost tracking list.";

        public const string F1Title = "Unit Boost";
        public const string F1Sub = "God Mode · Ammo · 3-Star";
        public const string F2Title = "Weaken Unit";
        public const string F2Sub = "Set target HP to 1";

        public const string ChipGodMode = "God Mode";
        public const string ChipInfAmmo = "Inf. Ammo";
        public const string ChipFastRank = "3-Star Kill";
        public const string ChipFastRankDesc = "3-Star on next kill";

        public const string CardGenTitle = "General & Resources";
        public const string CardGenRightHint = "Active In Match";
        public const string F5Title = "General All-in-One";
        public const string SubResTitle = "Resources";
        public const string SubResRight = "Cash / Power";
        public const string BtnAddMoneyTitle = "Cash +200M";
        public const string BtnAddMoneyTag = "Once";
        public const string BtnInfPowerTitle = "Inf. Power";
        public const string SubRankTitle = "General";
        public const string SubRankRight = "Rank / Pts";
        public const string BtnFiveStarTitle = "5-Star General";
        public const string BtnGenPtsTitle = "Gen Points +25";

        public const string CardGlobalTitle = "Global Toggles";
        public const string CardGlobalRightHint = "Toggle · Auto Restore";
        public const string ScopeLabel = "Target";
        public const string ScopeSelfMsg = "Shift+M Target: Self Only (for F3 / F4 / Fast Produce)";
        public const string ScopeAllMsg = "Shift+M Target: All Players (incl. AI; F6/F7 are local only)";

        public const string RowF3Title = "Fast Build";
        public const string RowF3Sub = "Instant & full-HP buildings";
        public const string RowF4Title = "Infinite Ammo";
        public const string RowF4Sub = "No weapon ammo consumption";
        public const string RowF6Title = "Reveal Map";
        public const string RowF6Sub = "Clear shroud anytime";
        public const string RowF7Title = "Reveal Stealth";
        public const string RowF7Sub = "Show stealthed units on map & radar";
        public const string RowProdTitle = "Fast Produce";
        public const string RowProdSub = "Instant units & upgrades";

        public const string ChkSubHotkeys = "Single Keys [\\P;',.]";
        public const string ChkSubHotkeysOn = "Enabled single-key shortcuts";
        public const string ChkSubHotkeysOff = "Disabled single-key shortcuts (anti-typing clash)";
        public const string ChkSound = "Audio Cues";
        public const string ChkSoundOn = "Enabled audio feedback";
        public const string ChkSoundOff = "Muted audio feedback";
        public const string BtnRestoreAll = "Restore All Patches";
        public const string MsgRestoreNeedAttach = "generalszh.exe not attached; nothing to restore.";
        public const string MsgRestoredAll = "Restored all memory patches and locks.";
        public const string BottomRightReadyFmt = "v2026-12-11 · AOB {0}/15 Ready";
        public const string BottomRightWaiting = "v2026-12-11 · AOB Waiting";

        public const string StatusAttachedMatch = "Attached generalszh.exe · In Match";
        public const string StatusAttachedMenu = "Attached generalszh.exe · In Menu";
        public const string StatusOrigExeFmt = "Original {0} detected · Unsupported";
        public const string StatusIncompatZh = "generalszh.exe detected · Incompatible";
        public const string StatusWaiting = "Waiting for generalszh.exe...";
        public const string PillRankLabel = "Rank";
        public const string PillRankValFmt = "{0} · {1} pts";
        public const string PillPowerLabel = "Power";
        public const string PillPowerLocked = "+9999 (Locked)";
        public const string PillMoneyLabel = "Cash";

        public const string HintAttachedMenu = "Enter Campaign / Skirmish to show live cash, power & rank";
        public const string HintOrigExe = "Only supports TheSuperHackers generalszh.exe (not original)";
        public const string HintIncompatZh = "AOB mismatch; use TheSuperHackers Community Edition";
        public const string HintWaiting = "Requires TheSuperHackers generalszh.exe; hotkeys auto-unlock";

        public const string MsgSubDisabledClick = "Single-key shortcuts disabled (re-enable at bottom-right).";
        public const string MsgF3On = "F3 Fast Build: Enabled";
        public const string MsgF3Off = "F3 Fast Build: Disabled & restored";
        public const string MsgF3Fail = "F3 Fast Build failed: game not attached.";
        public const string MsgF4On = "F4 Infinite Ammo: Enabled";
        public const string MsgF4Off = "F4 Infinite Ammo: Disabled & restored";
        public const string MsgF4Fail = "F4 Infinite Ammo failed: game not attached.";
        public const string MsgF6On = "F6 Reveal Map: Enabled";
        public const string MsgF6Off = "F6 Reveal Map: Disabled & restored";
        public const string MsgF6Fail = "F6 Reveal Map failed: game not attached.";
        public const string MsgF7On = "F7 Reveal Stealth: Enabled (visible on map & minimap)";
        public const string MsgF7Off = "F7 Reveal Stealth: Disabled & restored";
        public const string MsgF7Fail = "F7 Reveal Stealth failed: game not attached.";
        public const string MsgProdOn = "Shift+F Fast Produce: Enabled";
        public const string MsgProdOff = "Shift+S Normal Produce: Restored";
        public const string MsgProdFail = "Fast Produce failed: game not attached.";
        public const string MsgSingleFailFmt = "{0} failed: generalszh.exe not attached.";
        public const string MsgSingleOkFmt = "{0} enabled {2} on {1} unit(s)";
        public const string MsgSingleNoneFmt = "{0} No unit selected";
        public const string MsgPowerFailAttach = "' Inf. Power failed: generalszh.exe not attached.";
        public const string MsgPowerFailMatch = "' Inf. Power failed: enter a match first.";
        public const string MsgPowerOn = "' Locked Infinite Power (+9999)";
        public const string MsgPowerOff = "' Unlocked Power";
        public const string MsgF1FailAttach = "F1 Unit Boost failed: generalszh.exe not attached.";
        public const string MsgF1OkFmt = "F1 Unit Boost: Boosted {0} selected target(s)";
        public const string MsgF1None = "F1 Unit Boost: Select units or buildings first";
        public const string MsgF2FailAttach = "F2 Weaken Unit failed: generalszh.exe not attached.";
        public const string MsgF2OkFmt = "F2 Weaken Unit: Set {0} target(s) to 1 HP";
        public const string MsgF2None = "F2 Weaken Unit: Select target units or buildings first";
        public const string MsgF5FailAttach = "F5 General Boost failed: generalszh.exe not attached.";
        public const string MsgF5Ok = "F5 General Boost: +200M Cash + Inf. Power + 5-Star + 25 Pts";
        public const string MsgF5FailMatch = "F5 General Boost failed: enter a match first.";
        public const string MsgMoneyFailAttach = "; Cash +200M failed: generalszh.exe not attached.";
        public const string MsgMoneyOk = "; Added 200,000,000 Cash (unlocked, spends naturally)";
        public const string MsgNeedMatch = "Failed: enter a match first.";
        public const string MsgFiveStarFailAttach = ", 5-Star General failed: generalszh.exe not attached.";
        public const string MsgFiveStarOk = ", Maxed general XP; next build or kill hits 5-Star";
        public const string MsgGenPtsFailAttach = ". Gen Points +25 failed: generalszh.exe not attached.";
        public const string MsgGenPtsOk = ". Added 25 General Upgrade Points";

        public const string HelpTitle = "Guide & Hotkey Reference";
        public const string HelpCredit = "Reference by Kayb.S  ·  Community ed. by Mr.chen";
        public const string HelpInfoTitle = "Requirements & Notes (Tested: weekly-2026-12-11)";
        public const string HelpInfoTargetPrefix = "• Target: ";
        public const string HelpInfoTargetBody = "TheSuperHackers generalszh.exe (Original Generals.exe unsupported).";
        public const string HelpInfoRepoUrl = "https://github.com/TheSuperHackers/GeneralsGameCode";
        public const string HelpInfoLine2 = "• Design: AOB auto-scan, standalone green exe, zero runtime dependencies.";
        public const string HelpInfoLine3 = "• Scope: Single-player Campaign / Skirmish only; online play triggers CRC desync.";
        public const string HelpInfoLine4 = "• Usage: Click or box-select units (no double-click); exit auto-restores patches & fog.";
        public const string HelpSecMain = "Main Hotkeys (Active when game window is focused)";
        public const string HelpSecSub = "Single-Key Shortcuts (Toggle off at bottom-right while chatting)";
        public const string HelpSecSound = "Audio Cue Guide";
        public const string HelpBtnOk = "Got It";
        public const string MenuCopy = "Copy (Ctrl+C)";
        public const string MenuSelectAll = "Select All (Ctrl+A)";

        public static string[,] GetHelpMainRows()
        {
            return new string[,]
            {
                { "F1", "Boost Selected (God Mode + Inf. Ammo + 3-Star Kill)" },
                { "F2", "Weaken Selected (Set target HP to 1 & remove God Mode)" },
                { "F3", "Toggle Fast Build (Instant & full-HP buildings)" },
                { "F4", "Toggle Infinite Ammo (No weapon ammo consumption)" },
                { "F5", "General Boost (+200M Cash + Inf. Power + 5-Star + 25 Pts)" },
                { "F6", "Toggle Reveal Map (Anytime in/before match, local only)" },
                { "F7", "Toggle Reveal Stealth (Show enemy stealth units on map & radar)" },
                { "Shift+F / S", "Enable Fast Produce (Units & tech) / Restore normal" },
                { "Shift+M", "Switch Target Scope (Self / All for F3, F4 & Fast Produce)" }
            };
        }

        public static string[,] GetHelpSubRows()
        {
            return new string[,]
            {
                { "[", "God Mode", "Unit" },
                { "\\", "Infinite Ammo", "Unit" },
                { "P", "3-Star on Next Kill", "Unit" },
                { ";", "Cash +200M", "Resource" },
                { "'", "Lock Infinite Power", "Resource" },
                { ",", "5-Star General", "Rank" },
                { ".", "+25 General Upgrade Points", "Rank" }
            };
        }

        public static string[,] GetHelpSoundCards()
        {
            return new string[,]
            {
                { "Confirm Tone", "Enable / boost / cash" },
                { "Downward Chime", "Disable / clear / restore" },
                { "Low Alert", "No selection / not in match" }
            };
        }
#else
        public const string UiFontName = "Microsoft YaHei UI";
        public const string MainWindowTitle = "绝命时刻 · 社区版修改器";
        public const string DefaultFooterMsg = "提示：仅限单人战役 / 遭遇战（联机将触发 CRC 不同步）";

        public static readonly string[] ThemeItems = new string[] { "暗色", "亮色", "跟随系统" };
        public static readonly string[] ScopeItems = new string[] { "仅自己", "全局" };
        public static readonly string[] GenComboTags = new string[] { "+2亿金钱", "无限电力", "五星上将", "+25点数" };

        public const string CardUnitTitle = "单位修改";
        public const string CardUnitSub = "左键选中 / 框选";
        public const string BtnClearTrackedFmt = "追踪 {0} · 清空";
        public const string MsgNeedAttach = "操作失败：尚未附加 generalszh.exe。";
        public const string MsgClearedTracked = "已清空单选强化追踪列表。";

        public const string F1Title = "单位强化";
        public const string F1Sub = "无敌 · 弹药 · 升三星";
        public const string F2Title = "单位弱化";
        public const string F2Sub = "选中目标降至 1 血";

        public const string ChipGodMode = "无敌满血";
        public const string ChipInfAmmo = "无限弹药";
        public const string ChipFastRank = "快速升三星";
        public const string ChipFastRankDesc = "下次击杀升三星";

        public const string CardGenTitle = "将军与资源";
        public const string CardGenRightHint = "进入局内后生效";
        public const string F5Title = "将军一键强化";
        public const string SubResTitle = "资源";
        public const string SubResRight = "金钱 / 电力";
        public const string BtnAddMoneyTitle = "金钱 +2亿";
        public const string BtnAddMoneyTag = "单次";
        public const string BtnInfPowerTitle = "无限电力";
        public const string SubRankTitle = "军衔";
        public const string SubRankRight = "上将 / 点数";
        public const string BtnFiveStarTitle = "晋级五星上将";
        public const string BtnGenPtsTitle = "将军点数 +25";

        public const string CardGlobalTitle = "全局开关";
        public const string CardGlobalRightHint = "开启生效 · 关闭还原";
        public const string ScopeLabel = "生效对象";
        public const string ScopeSelfMsg = "Shift+M 生效对象：仅自己（作用于 F3 / F4 / 快速建造）";
        public const string ScopeAllMsg = "Shift+M 生效对象：全局（含电脑玩家，F6/F7 仅影响本机视野）";

        public const string RowF3Title = "快速建设";
        public const string RowF3Sub = "建筑秒建且直接满血";
        public const string RowF4Title = "弹药不减";
        public const string RowF4Sub = "武器弹药不消耗";
        public const string RowF6Title = "去战争迷雾";
        public const string RowF6Sub = "全图视野随时开关";
        public const string RowF7Title = "显示隐形";
        public const string RowF7Sub = "敌方隐形单位在地图与小地图显示";
        public const string RowProdTitle = "快速建造";
        public const string RowProdSub = "出兵与科技升级秒完成";

        public const string ChkSubHotkeys = "单键热键 [\\P;',.]";
        public const string ChkSubHotkeysOn = "已启用单键子热键";
        public const string ChkSubHotkeysOff = "已关闭单键子热键（防止聊天打字误触）";
        public const string ChkSound = "操作提示音";
        public const string ChkSoundOn = "已启用操作提示音";
        public const string ChkSoundOff = "已关闭操作提示音";
        public const string BtnRestoreAll = "一键还原全部";
        public const string MsgRestoreNeedAttach = "尚未附加 generalszh.exe，无需还原。";
        public const string MsgRestoredAll = "已还原全部代码补丁与锁定状态。";
        public const string BottomRightReadyFmt = "v2026-12-11 · AOB {0}/15 就绪";
        public const string BottomRightWaiting = "v2026-12-11 · AOB 等待附加";

        public const string StatusAttachedMatch = "已附加 generalszh.exe · 局内就绪";
        public const string StatusAttachedMenu = "已附加 generalszh.exe · 主菜单中";
        public const string StatusOrigExeFmt = "检测到原版 {0} · 不支持";
        public const string StatusIncompatZh = "检测到 generalszh.exe · 版本不兼容";
        public const string StatusWaiting = "等待 generalszh.exe 启动...";
        public const string PillRankLabel = "军衔";
        public const string PillRankValFmt = "{0} · {1} 点";
        public const string PillPowerLabel = "电力";
        public const string PillPowerLocked = "+9999 (锁定)";
        public const string PillMoneyLabel = "金钱";

        public const string HintAttachedMenu = "进入单人战役 / 遭遇战后自动显示金钱、电力与军衔数据";
        public const string HintOrigExe = "仅支持 TheSuperHackers 开源社区版 generalszh.exe，请勿使用原版";
        public const string HintIncompatZh = "特征码未匹配，请确认使用 TheSuperHackers 开源社区版";
        public const string HintWaiting = "需 TheSuperHackers 开源社区版 generalszh.exe，附加后自动解锁热键";

        public const string MsgSubDisabledClick = "已关闭单键子热键（可在右下角重新勾选启用）。";
        public const string MsgF3On = "F3 快速建设：已开启";
        public const string MsgF3Off = "F3 快速建设：已关闭并还原";
        public const string MsgF3Fail = "F3 快速建设操作失败：尚未附加游戏。";
        public const string MsgF4On = "F4 弹药不减：已开启";
        public const string MsgF4Off = "F4 弹药不减：已关闭并还原";
        public const string MsgF4Fail = "F4 弹药不减操作失败：尚未附加游戏。";
        public const string MsgF6On = "F6 去战争迷雾：已开启";
        public const string MsgF6Off = "F6 去战争迷雾：已关闭并还原";
        public const string MsgF6Fail = "F6 去战争迷雾操作失败：尚未附加游戏。";
        public const string MsgF7On = "F7 显示隐形：已开启（地图与小地图显示敌方隐形单位）";
        public const string MsgF7Off = "F7 显示隐形：已关闭并还原";
        public const string MsgF7Fail = "F7 显示隐形操作失败：尚未附加游戏。";
        public const string MsgProdOn = "Shift+F 快速建造：已开启";
        public const string MsgProdOff = "Shift+S 正常建造：已恢复";
        public const string MsgProdFail = "快速建造操作失败：尚未附加游戏。";
        public const string MsgSingleFailFmt = "{0} 操作失败：尚未附加 generalszh.exe。";
        public const string MsgSingleOkFmt = "{0} 选中 {1} 个单位已开启{2}";
        public const string MsgSingleNoneFmt = "{0} 当前未选中单位";
        public const string MsgPowerFailAttach = "' 无限电力操作失败：尚未附加 generalszh.exe。";
        public const string MsgPowerFailMatch = "' 无限电力操作失败：请先进入一局游戏。";
        public const string MsgPowerOn = "' 已开启锁定无限电力（+9999）";
        public const string MsgPowerOff = "' 已取消锁定电力";
        public const string MsgF1FailAttach = "F1 单位强化操作失败：尚未附加 generalszh.exe。";
        public const string MsgF1OkFmt = "F1 单位强化成功：已强化选中的 {0} 个目标";
        public const string MsgF1None = "F1 单位强化：请先选中单位或建筑";
        public const string MsgF2FailAttach = "F2 单位弱化操作失败：尚未附加 generalszh.exe。";
        public const string MsgF2OkFmt = "F2 单位弱化成功：已将 {0} 个目标降至 1 血";
        public const string MsgF2None = "F2 单位弱化：请先选中目标单位或建筑";
        public const string MsgF5FailAttach = "F5 将军强化操作失败：尚未附加 generalszh.exe。";
        public const string MsgF5Ok = "F5 将军强化：+2亿金钱 + 无限电力 + 五星上将 + 25点数";
        public const string MsgF5FailMatch = "F5 将军强化操作失败：请先进入一局游戏。";
        public const string MsgMoneyFailAttach = "; 金钱 +2亿操作失败：尚未附加 generalszh.exe。";
        public const string MsgMoneyOk = "; 已增加 200,000,000 金钱（不锁定，可自然消耗）";
        public const string MsgNeedMatch = "操作失败：请先进入一局游戏。";
        public const string MsgFiveStarFailAttach = ", 晋级五星上将操作失败：尚未附加 generalszh.exe。";
        public const string MsgFiveStarOk = ", 已填满将军经验，下一次建兵或击杀即升五星";
        public const string MsgGenPtsFailAttach = ". 将军点数 +25 操作失败：尚未附加 generalszh.exe。";
        public const string MsgGenPtsOk = ". 已增加 25 将军升级点数";

        public const string HelpTitle = "使用说明与快捷键速查";
        public const string HelpCredit = "参考 by Kayb.S  ·  社区版 by Mr.chen";
        public const string HelpInfoTitle = "运行要求与特性说明（已测适配 weekly-2026-12-11）";
        public const string HelpInfoTargetPrefix = "• 适配对象：";
        public const string HelpInfoTargetBody = "TheSuperHackers 开源社区版 generalszh.exe（不支持原版 Generals.exe）。";
        public const string HelpInfoRepoUrl = "https://github.com/TheSuperHackers/GeneralsGameCode";
        public const string HelpInfoLine2 = "• 技术特性：基于 AOB 特征码自动定位，单文件绿色运行，无需额外运行库。";
        public const string HelpInfoLine3 = "• 使用范围：仅限单人战役 / 遭遇战，联机修改内存会触发 CRC 不同步。";
        public const string HelpInfoLine4 = "• 操作说明：选中强化/弱化无需双击，左键点选/框选后按热键；退出自动还原代码与迷雾。";
        public const string HelpSecMain = "主功能快捷键（游戏窗口位于前台时响应）";
        public const string HelpSecSub = "单项微调快捷键（防打字冲突可在主界面右下角关闭）";
        public const string HelpSecSound = "提示音说明";
        public const string HelpBtnOk = "知道了";
        public const string MenuCopy = "复制 (Ctrl+C)";
        public const string MenuSelectAll = "全选 (Ctrl+A)";

        public static string[,] GetHelpMainRows()
        {
            return new string[,]
            {
                { "F1", "单位强化（无敌满血 + 无限弹药 + 下次击杀直达三星）" },
                { "F2", "单位弱化（选中目标降至 1 血并取消无敌）" },
                { "F3", "快速建设开关（建造建筑秒完成且直接满血）" },
                { "F4", "弹药不减开关（武器弹药不消耗）" },
                { "F5", "将军强化（+2亿金钱 + 无限电力 + 五星上将 + 25点数）" },
                { "F6", "去战争迷雾开关（开局前后均可随时开关，仅影响本机视野）" },
                { "F7", "显示隐形开关（敌方隐形单位在地图与小地图半透明/闪烁显示）" },
                { "Shift+F / S", "开启快速建造（出兵与科技秒完成） / 恢复正常建造" },
                { "Shift+M", "切换生效对象（仅自己 / 全局，作用于 F3、F4 与快速建造）" }
            };
        }

        public static string[,] GetHelpSubRows()
        {
            return new string[,]
            {
                { "[", "无敌满血", "单位" },
                { "\\", "无限弹药", "单位" },
                { "P", "快速升三星", "单位" },
                { ";", "金钱 +2亿", "资源" },
                { "'", "无限电力锁定", "资源" },
                { ",", "晋级五星上将", "军衔" },
                { ".", "+25 将军升级点数", "军衔" }
            };
        }

        public static string[,] GetHelpSoundCards()
        {
            return new string[,]
            {
                { "系统提示音", "开启功能 / 强化与金钱生效" },
                { "下行双音", "关闭开关 / 清空 / 一键还原" },
                { "低音提示", "未选中单位或未进入局内" }
            };
        }
#endif
    }

    internal static class UiDraw
    {
        public static bool PassThroughResizeHitTest(Control ctrl, ref Message m)
        {
            if (m.Msg != NativeMethods.WM_NCHITTEST) return false;
            MainForm mf = ctrl.FindForm() as MainForm;
            if (mf == null || mf.WindowState != FormWindowState.Normal) return false;
            long lp = m.LParam.ToInt64();
            int sx = unchecked((short)(lp & 0xFFFF));
            int sy = unchecked((short)((lp >> 16) & 0xFFFF));
            Point pt = mf.PointToClient(new Point(sx, sy));
            const int grip = 6;
            if (pt.X <= grip || pt.X >= mf.ClientSize.Width - grip || pt.Y <= grip || pt.Y >= mf.ClientSize.Height - grip)
            {
                m.Result = (IntPtr)NativeMethods.HTTRANSPARENT;
                return true;
            }
            return false;
        }

        public static GraphicsPath CreateRoundRect(Rectangle r, int radius)
        {
            GraphicsPath path = new GraphicsPath();
            int d = radius * 2;
            if (d <= 0)
            {
                path.AddRectangle(r);
                return path;
            }
            if (d > r.Width) d = r.Width;
            if (d > r.Height) d = r.Height;
            path.AddArc(r.X, r.Y, d, d, 180, 90);
            path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }

        public static void FillRoundRect(Graphics g, Color fill, Rectangle r, int radius)
        {
            using (GraphicsPath path = CreateRoundRect(r, radius))
            using (SolidBrush br = new SolidBrush(fill))
            {
                g.FillPath(br, path);
            }
        }

        public static void DrawRoundRect(Graphics g, Color stroke, Rectangle r, int radius, float width)
        {
            Rectangle rr = new Rectangle(r.X, r.Y, r.Width - 1, r.Height - 1);
            using (GraphicsPath path = CreateRoundRect(rr, radius))
            using (Pen pen = new Pen(stroke, width))
            {
                g.DrawPath(pen, path);
            }
        }

        public static void DrawKeyCap(Graphics g, ThemePalette pal, Font font, string text, int x, int y, int minW, int h, out int drawnW)
        {
            SizeF sz = g.MeasureString(text, font);
            drawnW = Math.Max(minW, (int)Math.Ceiling(sz.Width) + 12);
            Rectangle r = new Rectangle(x, y, drawnW, h);
            FillRoundRect(g, pal.KeyBg, r, 5);
            DrawRoundRect(g, pal.KeyBorder, r, 5, 1.0f);
            using (SolidBrush br = new SolidBrush(pal.Text))
            {
                StringFormat sf = new StringFormat();
                sf.Alignment = StringAlignment.Center;
                sf.LineAlignment = StringAlignment.Center;
                g.DrawString(text, font, br, new RectangleF(r.X, r.Y - 0.5f, r.Width, r.Height), sf);
            }
        }

        public static void DrawSwitch(Graphics g, ThemePalette pal, Rectangle r, bool isOn)
        {
            Color track = isOn ? pal.SwitchOn : pal.SwitchOff;
            FillRoundRect(g, track, r, r.Height / 2);
            int pad = 3;
            int knobSz = r.Height - pad * 2;
            int kx = isOn ? (r.Right - pad - knobSz) : (r.X + pad);
            Rectangle knobRect = new Rectangle(kx, r.Y + pad, knobSz, knobSz);
            using (SolidBrush br = new SolidBrush(pal.SwitchKnob))
            {
                g.FillEllipse(br, knobRect);
            }
        }
    }

    internal sealed class SegmentedControl : Control
    {
        public string[] Items = new string[0];
        public int SelectedIndex;
        public ThemePalette Palette;
        public bool AccentActiveAmber;
        public Color[] CustomActiveBg;
        public Color[] CustomActiveFg;
        public Color[] CustomActiveBorder;
        public int DesignWidth;
        public int DesignHeight;

        private int _hoverIdx = -1;

        public event EventHandler SelectedIndexChanged;

        public SegmentedControl()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
            Cursor = Cursors.Hand;
            Font = new Font(UiText.UiFontName, 8.0f, FontStyle.Bold);
        }

        protected override void WndProc(ref Message m)
        {
            if (UiDraw.PassThroughResizeHitTest(this, ref m)) return;
            base.WndProc(ref m);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            int idx = HitTest(e.X);
            if (idx != _hoverIdx)
            {
                _hoverIdx = idx;
                Invalidate();
            }
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            _hoverIdx = -1;
            Invalidate();
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left) return;
            int idx = HitTest(e.X);
            if (idx >= 0 && idx < Items.Length && idx != SelectedIndex)
            {
                SelectedIndex = idx;
                Invalidate();
                if (SelectedIndexChanged != null) SelectedIndexChanged(this, EventArgs.Empty);
            }
        }

        private int HitTest(int x)
        {
            if (Items == null || Items.Length == 0 || Width <= 0) return -1;
            int dw = DesignWidth > 0 ? DesignWidth : Width;
            float ux = x * (dw / (float)Width);
            int pad = 2;
            float segW = (dw - pad * 2) / (float)Items.Length;
            int idx = (int)((ux - pad) / segW);
            if (idx < 0 || idx >= Items.Length) return -1;
            return idx;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            if (Palette == null || Items == null || Items.Length == 0) return;
            int dw = DesignWidth > 0 ? DesignWidth : Width;
            int dh = DesignHeight > 0 ? DesignHeight : Height;
            float sxScale = dw > 0 ? Width / (float)dw : 1.0f;
            float syScale = dh > 0 ? Height / (float)dh : 1.0f;

            Graphics g = e.Graphics;
            GraphicsState gs = g.Save();
            if (Math.Abs(sxScale - 1.0f) > 0.001f || Math.Abs(syScale - 1.0f) > 0.001f)
            {
                g.ScaleTransform(sxScale, syScale);
            }
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

            Rectangle outer = new Rectangle(0, 0, dw, dh);
            UiDraw.FillRoundRect(g, Palette.SegBg, outer, 7);
            UiDraw.DrawRoundRect(g, Palette.Border, outer, 7, 1.0f);

            int pad = 2;
            float segW = (dw - pad * 2) / (float)Items.Length;
            StringFormat sf = new StringFormat();
            sf.Alignment = StringAlignment.Center;
            sf.LineAlignment = StringAlignment.Center;

            for (int i = 0; i < Items.Length; i++)
            {
                int sx = pad + (int)Math.Round(i * segW);
                int ex = pad + (int)Math.Round((i + 1) * segW);
                Rectangle sr = new Rectangle(sx, pad, Math.Max(1, ex - sx), dh - pad * 2);

                bool selected = (i == SelectedIndex);
                if (selected)
                {
                    Color bg = (CustomActiveBg != null && i < CustomActiveBg.Length)
                        ? CustomActiveBg[i]
                        : (AccentActiveAmber && i == 1 ? Palette.AmberBg : Palette.BlueBgHover);
                    Color bd = (CustomActiveBorder != null && i < CustomActiveBorder.Length)
                        ? CustomActiveBorder[i]
                        : (AccentActiveAmber && i == 1 ? Palette.AmberBorder : Palette.BlueBorder);
                    UiDraw.FillRoundRect(g, bg, sr, 5);
                    UiDraw.DrawRoundRect(g, bd, sr, 5, 1.0f);
                }
                else if (i == _hoverIdx)
                {
                    UiDraw.FillRoundRect(g, Palette.SurfaceHover, sr, 5);
                }

                Color fg = selected
                    ? ((CustomActiveFg != null && i < CustomActiveFg.Length)
                        ? CustomActiveFg[i]
                        : (AccentActiveAmber && i == 1 ? Palette.AmberText : Palette.BlueText))
                    : Palette.TextDim;

                using (SolidBrush br = new SolidBrush(fg))
                {
                    g.DrawString(Items[i], Font, br, sr, sf);
                }
            }
            g.Restore(gs);
        }
    }

    internal sealed class CustomCheck : Control
    {
        private bool _checked = true;
        private bool _hover;
        public ThemePalette Palette;
        public int DesignWidth;
        public int DesignHeight;

        public bool Checked
        {
            get { return _checked; }
            set
            {
                if (_checked != value)
                {
                    _checked = value;
                    Invalidate();
                }
            }
        }

        public event EventHandler CheckedChanged;

        public CustomCheck()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
            Cursor = Cursors.Hand;
            Font = new Font(UiText.UiFontName, 8.25f, FontStyle.Regular);
        }

        protected override void WndProc(ref Message m)
        {
            if (UiDraw.PassThroughResizeHitTest(this, ref m)) return;
            base.WndProc(ref m);
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            base.OnMouseEnter(e);
            _hover = true;
            Invalidate();
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            _hover = false;
            Invalidate();
        }

        protected override void OnClick(EventArgs e)
        {
            base.OnClick(e);
            _checked = !_checked;
            Invalidate();
            if (CheckedChanged != null) CheckedChanged(this, EventArgs.Empty);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            if (Palette == null) return;
            int dw = DesignWidth > 0 ? DesignWidth : Width;
            int dh = DesignHeight > 0 ? DesignHeight : Height;
            float sxScale = dw > 0 ? Width / (float)dw : 1.0f;
            float syScale = dh > 0 ? Height / (float)dh : 1.0f;

            Graphics g = e.Graphics;
            GraphicsState gs = g.Save();
            if (Math.Abs(sxScale - 1.0f) > 0.001f || Math.Abs(syScale - 1.0f) > 0.001f)
            {
                g.ScaleTransform(sxScale, syScale);
            }
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

            int boxSz = 15;
            int by = (dh - boxSz) / 2;
            Rectangle box = new Rectangle(0, by, boxSz, boxSz);

            if (_checked)
            {
                UiDraw.FillRoundRect(g, Palette.SwitchOn, box, 4);
                using (Pen pen = new Pen(Color.White, 1.8f))
                {
                    pen.StartCap = LineCap.Round;
                    pen.EndCap = LineCap.Round;
                    pen.LineJoin = LineJoin.Round;
                    g.DrawLines(pen, new PointF[]
                    {
                        new PointF(box.X + 3.5f, box.Y + 7.8f),
                        new PointF(box.X + 6.3f, box.Y + 10.6f),
                        new PointF(box.X + 11.5f, box.Y + 4.4f)
                    });
                }
            }
            else
            {
                UiDraw.FillRoundRect(g, _hover ? Palette.SurfaceHover : Palette.KeyBg, box, 4);
                UiDraw.DrawRoundRect(g, Palette.BorderStrong, box, 4, 1.0f);
            }

            using (SolidBrush br = new SolidBrush(Palette.TextMuted))
            {
                StringFormat sf = new StringFormat();
                sf.Alignment = StringAlignment.Near;
                sf.LineAlignment = StringAlignment.Center;
                g.DrawString(Text, Font, br, new RectangleF(boxSz + 6, 0, dw - boxSz - 6, dh), sf);
            }
            g.Restore(gs);
        }
    }

    internal sealed class ActionControl : Control
    {
        public Action<Graphics, ThemePalette, Rectangle, bool, bool> PaintHandler;
        public ThemePalette Palette;
        public int DesignWidth;
        public int DesignHeight;
        private bool _hover;
        private bool _pressed;

        public ActionControl()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
            Cursor = Cursors.Hand;
        }

        protected override void WndProc(ref Message m)
        {
            if (UiDraw.PassThroughResizeHitTest(this, ref m)) return;
            base.WndProc(ref m);
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            base.OnMouseEnter(e);
            _hover = true;
            Invalidate();
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            _hover = false;
            _pressed = false;
            Invalidate();
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button == MouseButtons.Left)
            {
                _pressed = true;
                Invalidate();
            }
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (_pressed)
            {
                _pressed = false;
                Invalidate();
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            if (Palette == null || PaintHandler == null) return;
            int dw = DesignWidth > 0 ? DesignWidth : Width;
            int dh = DesignHeight > 0 ? DesignHeight : Height;
            float sxScale = dw > 0 ? Width / (float)dw : 1.0f;
            float syScale = dh > 0 ? Height / (float)dh : 1.0f;

            Graphics g = e.Graphics;
            GraphicsState gs = g.Save();
            if (Math.Abs(sxScale - 1.0f) > 0.001f || Math.Abs(syScale - 1.0f) > 0.001f)
            {
                g.ScaleTransform(sxScale, syScale);
            }
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
            PaintHandler(g, Palette, new Rectangle(0, 0, dw, dh), _hover, _pressed);
            g.Restore(gs);
        }
    }

    internal sealed class SurfaceBox : Panel
    {
        public Action<Graphics, ThemePalette, Rectangle> PaintOverlay;
        public ThemePalette Palette;
        public int CornerRadius = 10;
        public bool UseCardShadowBg = true;
        public int DesignWidth;
        public int DesignHeight;

        public SurfaceBox()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        }

        protected override void WndProc(ref Message m)
        {
            if (UiDraw.PassThroughResizeHitTest(this, ref m)) return;
            base.WndProc(ref m);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            if (Palette == null)
            {
                base.OnPaint(e);
                return;
            }
            int dw = DesignWidth > 0 ? DesignWidth : Width;
            int dh = DesignHeight > 0 ? DesignHeight : Height;
            float sxScale = dw > 0 ? Width / (float)dw : 1.0f;
            float syScale = dh > 0 ? Height / (float)dh : 1.0f;

            Graphics g = e.Graphics;
            GraphicsState gs = g.Save();
            if (Math.Abs(sxScale - 1.0f) > 0.001f || Math.Abs(syScale - 1.0f) > 0.001f)
            {
                g.ScaleTransform(sxScale, syScale);
            }
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

            Rectangle r = new Rectangle(0, 0, dw, dh);
            UiDraw.FillRoundRect(g, UseCardShadowBg ? Palette.Surface : Palette.Surface2, r, CornerRadius);
            if (PaintOverlay != null)
            {
                PaintOverlay(g, Palette, r);
            }
            UiDraw.DrawRoundRect(g, UseCardShadowBg ? Palette.BorderStrong : Palette.Border, r, CornerRadius, 1.0f);
            g.Restore(gs);
        }
    }

    internal sealed class EdgePanel : Panel
    {
        public int DesignWidth;
        public int DesignHeight;

        public EdgePanel()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        }

        protected override void WndProc(ref Message m)
        {
            if (UiDraw.PassThroughResizeHitTest(this, ref m)) return;
            base.WndProc(ref m);
        }
    }

    internal sealed class HelpDialogForm : Form
    {
        private readonly ThemePalette _pal;
        private readonly Font _fontBold = new Font(UiText.UiFontName, 8.75f, FontStyle.Bold);
        private readonly Font _fontNorm = new Font(UiText.UiFontName, 8.25f, FontStyle.Regular);
        private readonly Font _fontMono = new Font("Consolas", 8.25f, FontStyle.Bold);
        private readonly Font _fontTitle = new Font(UiText.UiFontName, 9.5f, FontStyle.Bold);
        private readonly Font _fontSmall = new Font(UiText.UiFontName, 7.5f, FontStyle.Regular);

        public HelpDialogForm(ThemePalette pal)
        {
            _pal = pal;
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.CenterParent;
            ShowInTaskbar = false;
            AutoScaleMode = AutoScaleMode.Dpi;
            ClientSize = new Size(556, 758);
            BackColor = pal.WinBg;
            KeyPreview = true;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer, true);

            KeyDown += delegate(object sender, KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Escape) Close();
            };

            BuildHelpUi();
        }

        private void BuildHelpUi()
        {
            Panel titleBar = new Panel();
            titleBar.Location = new Point(1, 1);
            titleBar.Size = new Size(ClientSize.Width - 2, 42);
            titleBar.BackColor = _pal.Titlebar;
            titleBar.MouseDown += delegate(object sender, MouseEventArgs e)
            {
                if (e.Button == MouseButtons.Left)
                {
                    NativeMethods.ReleaseCapture();
                    NativeMethods.SendMessage(Handle, NativeMethods.WM_NCLBUTTONDOWN, NativeMethods.HTCAPTION, 0);
                }
            };
            titleBar.Paint += delegate(object sender, PaintEventArgs e)
            {
                Graphics g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
                using (Pen p = new Pen(_pal.BlueText, 1.5f))
                {
                    g.DrawEllipse(p, 14, 14, 14, 14);
                }
                using (SolidBrush br = new SolidBrush(_pal.BlueText))
                {
                    g.FillEllipse(br, 20, 17, 2, 2);
                    g.FillRectangle(br, 20, 20, 2, 5);
                }
                using (SolidBrush br = new SolidBrush(_pal.Text))
                {
                    g.DrawString(UiText.HelpTitle, _fontTitle, br, 34, 12);
                }
                using (SolidBrush brCredit = new SolidBrush(_pal.TextMuted))
                using (StringFormat sf = new StringFormat())
                {
                    sf.Alignment = StringAlignment.Far;
                    g.DrawString(UiText.HelpCredit, _fontNorm, brCredit, titleBar.Width - 46, 13, sf);
                }
                using (Pen borderPen = new Pen(_pal.Border))
                {
                    g.DrawLine(borderPen, 0, titleBar.Height - 1, titleBar.Width, titleBar.Height - 1);
                }
            };
            Controls.Add(titleBar);

            ActionControl btnX = new ActionControl();
            btnX.Palette = _pal;
            btnX.Location = new Point(titleBar.Width - 36, 7);
            btnX.Size = new Size(28, 28);
            btnX.PaintHandler = delegate(Graphics g, ThemePalette pal, Rectangle r, bool hover, bool pressed)
            {
                if (hover) UiDraw.FillRoundRect(g, pal.RedBg, r, 6);
                using (Pen pen = new Pen(hover ? pal.RedText : pal.TextMuted, 1.6f))
                {
                    g.DrawLine(pen, r.X + 9, r.Y + 9, r.Right - 9, r.Bottom - 9);
                    g.DrawLine(pen, r.Right - 9, r.Y + 9, r.X + 9, r.Bottom - 9);
                }
            };
            btnX.Click += delegate { Close(); };
            titleBar.Controls.Add(btnX);

            Panel scroll = new Panel();
            scroll.Location = new Point(1, 43);
            scroll.Size = new Size(ClientSize.Width - 2, ClientSize.Height - 94);
            scroll.BackColor = _pal.WinBg;
            scroll.AutoScroll = true;
            Controls.Add(scroll);

            int y = 12;
            int w = scroll.ClientSize.Width - 28;

            // Section 1: Notice + AOB explanation (selectable & copyable RichTextBox)
            SurfaceBox infoCard = new SurfaceBox();
            infoCard.Palette = _pal;
            infoCard.Location = new Point(14, y);
            infoCard.Size = new Size(w, 144);
            infoCard.PaintOverlay = delegate(Graphics g, ThemePalette pal, Rectangle r)
            {
                UiDraw.FillRoundRect(g, pal.BlueBg, r, 10);
                UiDraw.DrawRoundRect(g, pal.BlueBorder, r, 10, 1.0f);
            };
            scroll.Controls.Add(infoCard);

            RichTextBox infoBox = new RichTextBox();
            infoBox.BorderStyle = BorderStyle.None;
            infoBox.BackColor = _pal.BlueBg;
            infoBox.ForeColor = _pal.Text;
            infoBox.Font = _fontNorm;
            infoBox.ReadOnly = true;
            infoBox.TabStop = false;
            infoBox.WordWrap = false;
            infoBox.DetectUrls = false;
            infoBox.ScrollBars = RichTextBoxScrollBars.None;
            infoBox.ShortcutsEnabled = true;
            infoBox.Cursor = Cursors.IBeam;
            infoBox.Location = new Point(12, 8);
            infoBox.Size = new Size(w - 24, 128);
            infoCard.Controls.Add(infoBox);

            Color redMark = _pal.IsDark ? Color.FromArgb(248, 113, 113) : _pal.RedText;
            int line1Start = 0;
            int bodyStart = 0;
            int urlStart = 0;
            int restStart = 0;

            MethodInvoker populateInfoBox = delegate
            {
                infoBox.Clear();
                infoBox.AppendText(UiText.HelpInfoTitle + "\n");
                line1Start = infoBox.TextLength;
                infoBox.AppendText(UiText.HelpInfoTargetPrefix);
                bodyStart = infoBox.TextLength;
                infoBox.AppendText(UiText.HelpInfoTargetBody + "\n");
                urlStart = infoBox.TextLength;
                infoBox.AppendText(UiText.HelpInfoRepoUrl + "\n");
                restStart = infoBox.TextLength;
                infoBox.AppendText(UiText.HelpInfoLine2 + "\n" + UiText.HelpInfoLine3 + "\n" + UiText.HelpInfoLine4);

                infoBox.Select(0, UiText.HelpInfoTitle.Length);
                infoBox.SelectionFont = _fontBold;
                infoBox.SelectionColor = _pal.BlueText;

                infoBox.Select(line1Start, urlStart - line1Start);
                infoBox.SelectionFont = _fontNorm;
                infoBox.SelectionColor = redMark;

                infoBox.Select(urlStart, UiText.HelpInfoRepoUrl.Length);
                infoBox.SelectionFont = new Font(_fontNorm, FontStyle.Underline);
                infoBox.SelectionColor = _pal.BlueText;

                infoBox.Select(restStart, infoBox.TextLength - restStart);
                infoBox.SelectionFont = _fontNorm;
                infoBox.SelectionColor = _pal.Text;

                int baseOriginX = infoBox.GetPositionFromCharIndex(line1Start).X;
                int targetBodyX = infoBox.GetPositionFromCharIndex(bodyStart).X;
                int urlIndent = Math.Max(0, targetBodyX - baseOriginX);
                infoBox.Select(urlStart, UiText.HelpInfoRepoUrl.Length);
                infoBox.SelectionIndent = urlIndent;
                infoBox.Select(0, 0);
            };
            infoBox.HandleCreated += delegate { populateInfoBox(); };

            ContextMenuStrip rtbMenu = new ContextMenuStrip();
            ToolStripMenuItem miCopy = new ToolStripMenuItem(UiText.MenuCopy);
            miCopy.Click += delegate { if (infoBox.SelectionLength > 0) infoBox.Copy(); };
            ToolStripMenuItem miSelectAll = new ToolStripMenuItem(UiText.MenuSelectAll);
            miSelectAll.Click += delegate { infoBox.SelectAll(); };
            rtbMenu.Opening += delegate { miCopy.Enabled = infoBox.SelectionLength > 0; };
            rtbMenu.Items.Add(miCopy);
            rtbMenu.Items.Add(miSelectAll);
            infoBox.ContextMenuStrip = rtbMenu;

            infoBox.MouseMove += delegate(object sender, MouseEventArgs me)
            {
                int idx = infoBox.GetCharIndexFromPosition(me.Location);
                bool overUrl = (idx >= urlStart && idx < urlStart + UiText.HelpInfoRepoUrl.Length);
                infoBox.Cursor = overUrl ? Cursors.Hand : Cursors.IBeam;
            };
            infoBox.MouseUp += delegate(object sender, MouseEventArgs me)
            {
                if (me.Button == MouseButtons.Left && infoBox.SelectionLength == 0)
                {
                    int idx = infoBox.GetCharIndexFromPosition(me.Location);
                    if (idx >= urlStart && idx < urlStart + UiText.HelpInfoRepoUrl.Length)
                    {
                        try { Process.Start(UiText.HelpInfoRepoUrl); } catch { }
                    }
                }
            };
            y += 154;

            // Section 2: Main hotkeys
            Label lblMain = new Label();
            lblMain.Text = UiText.HelpSecMain;
            lblMain.Font = _fontBold;
            lblMain.ForeColor = _pal.Text;
            lblMain.Location = new Point(14, y);
            lblMain.Size = new Size(w, 20);
            scroll.Controls.Add(lblMain);
            y += 22;

            string[,] mainRows = UiText.GetHelpMainRows();

            int rowH = 26;
            SurfaceBox mainCard = new SurfaceBox();
            mainCard.Palette = _pal;
            mainCard.Location = new Point(14, y);
            mainCard.Size = new Size(w, rowH * (mainRows.GetLength(0)));
            mainCard.PaintOverlay = delegate(Graphics g, ThemePalette pal, Rectangle r)
            {
                for (int i = 0; i < mainRows.GetLength(0); i++)
                {
                    int ry = i * rowH;
                    if (i > 0)
                    {
                        using (Pen p = new Pen(pal.Border)) g.DrawLine(p, 0, ry, r.Width, ry);
                    }
                    int drawnW;
                    UiDraw.DrawKeyCap(g, pal, _fontMono, mainRows[i, 0], 10, ry + 3, 28, 20, out drawnW);
                    using (SolidBrush br = new SolidBrush(pal.TextMuted))
                    {
                        g.DrawString(mainRows[i, 1], _fontNorm, br, 10 + Math.Max(drawnW, 84) + 8, ry + 5);
                    }
                }
            };
            scroll.Controls.Add(mainCard);
            y += mainCard.Height + 10;

            // Section 3: Single key hotkeys
            Label lblSub = new Label();
            lblSub.Text = UiText.HelpSecSub;
            lblSub.Font = _fontBold;
            lblSub.ForeColor = _pal.Text;
            lblSub.Location = new Point(14, y);
            lblSub.Size = new Size(w, 20);
            scroll.Controls.Add(lblSub);
            y += 22;

            string[,] subRows = UiText.GetHelpSubRows();

            int colW = (w - 8) / 2;
            for (int i = 0; i < subRows.GetLength(0); i++)
            {
                int col = i % 2;
                int row = i / 2;
                bool isLastFull = (i == subRows.GetLength(0) - 1 && (subRows.GetLength(0) % 2) == 1);
                int cw = isLastFull ? w : colW;
                int cx = 14 + (isLastFull ? 0 : col * (colW + 8));
                int cy = y + row * 30;
                int idx = i;

                SurfaceBox sb = new SurfaceBox();
                sb.Palette = _pal;
                sb.CornerRadius = 7;
                sb.Location = new Point(cx, cy);
                sb.Size = new Size(cw, 26);
                sb.PaintOverlay = delegate(Graphics g, ThemePalette pal, Rectangle r)
                {
                    int drawnW;
                    UiDraw.DrawKeyCap(g, pal, _fontMono, subRows[idx, 0], 8, 3, 24, 20, out drawnW);
                    using (SolidBrush br = new SolidBrush(pal.TextMuted))
                    {
                        g.DrawString(subRows[idx, 1], _fontNorm, br, 8 + drawnW + 8, 5);
                    }
                    using (SolidBrush brDim = new SolidBrush(pal.TextDim))
                    {
                        StringFormat sf = new StringFormat();
                        sf.Alignment = StringAlignment.Far;
                        g.DrawString(subRows[idx, 2], _fontNorm, brDim, r.Width - 10, 5, sf);
                    }
                };
                scroll.Controls.Add(sb);
            }
            y += ((subRows.GetLength(0) + 1) / 2) * 30 + 6;

            // Section 4: Audio explanation
            Label lblSound = new Label();
            lblSound.Text = UiText.HelpSecSound;
            lblSound.Font = _fontBold;
            lblSound.ForeColor = _pal.Text;
            lblSound.Location = new Point(14, y);
            lblSound.Size = new Size(w, 20);
            scroll.Controls.Add(lblSound);
            y += 22;

            string[,] soundCards = UiText.GetHelpSoundCards();
            int sw = (w - 12) / 3;
            for (int i = 0; i < 3; i++)
            {
                int idx = i;
                SurfaceBox sc = new SurfaceBox();
                sc.Palette = _pal;
                sc.CornerRadius = 8;
                sc.Location = new Point(14 + i * (sw + 6), y);
                sc.Size = new Size(sw, 48);
                sc.PaintOverlay = delegate(Graphics g, ThemePalette pal, Rectangle r)
                {
                    Color c = idx == 0 ? pal.GreenText : (idx == 1 ? pal.BlueText : pal.AmberText);
                    using (SolidBrush brHead = new SolidBrush(c))
                    using (SolidBrush brSub = new SolidBrush(pal.TextDim))
                    {
                        g.DrawString(soundCards[idx, 0], _fontBold, brHead, 8, 7);
                        g.DrawString(soundCards[idx, 1], _fontSmall, brSub, 8, 25);
                    }
                };
                scroll.Controls.Add(sc);
            }

            // Footer with "知道了"
            Panel footer = new Panel();
            footer.Location = new Point(1, ClientSize.Height - 50);
            footer.Size = new Size(ClientSize.Width - 2, 49);
            footer.BackColor = _pal.Titlebar;
            footer.Paint += delegate(object sender, PaintEventArgs e)
            {
                using (Pen p = new Pen(_pal.Border)) e.Graphics.DrawLine(p, 0, 0, footer.Width, 0);
            };
            Controls.Add(footer);

            ActionControl btnOk = new ActionControl();
            btnOk.Palette = _pal;
            btnOk.Location = new Point(footer.Width - 102, 10);
            btnOk.Size = new Size(88, 30);
            btnOk.PaintHandler = delegate(Graphics g, ThemePalette pal, Rectangle r, bool hover, bool pressed)
            {
                Color bg = Color.FromArgb(14, 165, 233);
                if (hover) bg = Color.FromArgb(2, 132, 199);
                UiDraw.FillRoundRect(g, bg, r, 7);
                using (SolidBrush br = new SolidBrush(Color.White))
                {
                    StringFormat sf = new StringFormat();
                    sf.Alignment = StringAlignment.Center;
                    sf.LineAlignment = StringAlignment.Center;
                    g.DrawString(UiText.HelpBtnOk, _fontBold, br, r, sf);
                }
            };
            btnOk.Click += delegate { Close(); };
            footer.Controls.Add(btnOk);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            using (Pen pen = new Pen(_pal.BorderStrong))
            {
                e.Graphics.DrawRectangle(pen, 0, 0, Width - 1, Height - 1);
            }
        }
    }

    internal sealed class MainForm : Form
    {
        private readonly GameTrainerBackend _backend = new GameTrainerBackend();
        private readonly SoundFeedback _sound = new SoundFeedback();
        private readonly Timer _timer = new Timer();
        private readonly Dictionary<int, bool> _prevKeys = new Dictionary<int, bool>();

        private ThemeMode _themeMode = ThemeMode.FollowSystem;
        private ThemePalette _pal;
        private Icon _appIcon;

        private EdgePanel _titleBar;
        private SegmentedControl _segTheme;
        private SurfaceBox _statusCard;

        private SurfaceBox _cardUnit;
        private ActionControl _btnClearTracked;

        private SurfaceBox _cardGen;
        private ActionControl _btnInfPowerRow;

        private SurfaceBox _cardGlobal;
        private SegmentedControl _segScope;
        private ActionControl _rowFastBuild;
        private ActionControl _rowInfAmmo;
        private ActionControl _rowRevealMap;
        private ActionControl _rowRevealStealth;
        private ActionControl _rowFastProd;

        private SurfaceBox _cardBottomRight;
        private CustomCheck _chkSubHotkeys;
        private CustomCheck _chkSoundFeedback;
        private ActionControl _btnRestoreAll;

        private EdgePanel _bottomBar;
        private string _footerMsg = UiText.DefaultFooterMsg;
        private bool _footerIsWarn;

        private readonly Dictionary<Control, Rectangle> _baseBounds = new Dictionary<Control, Rectangle>();
        private Size _baseClientSize;
        private float _uiScale = 1.0f;

        private bool _attached;
        private bool _inMatch;
        private GameTrainerBackend.AttachFailureReason _attachFail = GameTrainerBackend.AttachFailureReason.Waiting;
        private string _detectedExeName = "";
        private uint _liveMoney;
        private int _liveProd;
        private int _liveCons;
        private int _liveRank;
        private int _livePts;
        private int _liveSel;

        private readonly Font _fTitle = new Font(UiText.UiFontName, 9.5f, FontStyle.Bold);
        private readonly Font _fHead = new Font(UiText.UiFontName, 8.75f, FontStyle.Bold);
        private readonly Font _fBtnBig = new Font(UiText.UiFontName, 9.5f, FontStyle.Bold);
        private readonly Font _fBody = new Font(UiText.UiFontName, 8.25f, FontStyle.Regular);
        private readonly Font _fBodyBold = new Font(UiText.UiFontName, 8.25f, FontStyle.Bold);
        private readonly Font _fSub = new Font(UiText.UiFontName, 7.75f, FontStyle.Regular);
        private readonly Font _fMono = new Font("Consolas", 8.25f, FontStyle.Bold);

        private const int VK_SHIFT = 0x10;
        private const int VK_F1 = 0x70;
        private const int VK_F2 = 0x71;
        private const int VK_F3 = 0x72;
        private const int VK_F4 = 0x73;
        private const int VK_F5 = 0x74;
        private const int VK_F6 = 0x75;
        private const int VK_F7 = 0x76;
        private const int VK_F = 0x46;
        private const int VK_M = 0x4D;
        private const int VK_S = 0x53;
        private const int VK_P = 0x50;
        private const int VK_OEM_4 = 0xDB; // [
        private const int VK_OEM_5 = 0xDC; // \
        private const int VK_OEM_1 = 0xBA; // ;
        private const int VK_OEM_7 = 0xDE; // '
        private const int VK_OEM_COMMA = 0xBC; // ,
        private const int VK_OEM_PERIOD = 0xBE; // .

        public MainForm()
        {
            Text = UiText.MainWindowTitle;
            FormBorderStyle = FormBorderStyle.None;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            Font = new Font(UiText.UiFontName, 8.5f);
            AutoScaleMode = AutoScaleMode.Dpi;
            ClientSize = new Size(790, 548);
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);

            try
            {
                _appIcon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
                if (_appIcon != null) Icon = _appIcon;
            }
            catch
            {
            }

            _pal = ThemePalette.Create(_themeMode);
            BuildUi();
            ApplyTheme(_themeMode);

            SystemEvents.UserPreferenceChanged += OnSystemPreferenceChanged;

            _timer.Interval = 100;
            _timer.Tick += OnTimerTick;
            _timer.Start();

            FormClosing += delegate
            {
                _timer.Stop();
                SystemEvents.UserPreferenceChanged -= OnSystemPreferenceChanged;
                _sound.Dispose();
                _backend.Dispose();
            };
        }

        private void OnSystemPreferenceChanged(object sender, UserPreferenceChangedEventArgs e)
        {
            if (_themeMode == ThemeMode.FollowSystem && IsHandleCreated)
            {
                BeginInvoke(new MethodInvoker(delegate { ApplyTheme(ThemeMode.FollowSystem); }));
            }
        }

        private void BeginWindowDrag(object sender, MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left)
            {
                NativeMethods.ReleaseCapture();
                NativeMethods.SendMessage(Handle, NativeMethods.WM_NCLBUTTONDOWN, NativeMethods.HTCAPTION, 0);
            }
        }

        private void BuildUi()
        {
            // Top 3px accent stripe + custom titlebar (y=3..45)
            _titleBar = new EdgePanel();
            _titleBar.Location = new Point(1, 3);
            _titleBar.Size = new Size(ClientSize.Width - 2, 42);
            _titleBar.MouseDown += BeginWindowDrag;
            _titleBar.Paint += delegate(object sender, PaintEventArgs e)
            {
                int dw = _titleBar.DesignWidth > 0 ? _titleBar.DesignWidth : _titleBar.Width;
                int dh = _titleBar.DesignHeight > 0 ? _titleBar.DesignHeight : _titleBar.Height;
                float sxScale = dw > 0 ? _titleBar.Width / (float)dw : 1.0f;
                float syScale = dh > 0 ? _titleBar.Height / (float)dh : 1.0f;

                Graphics g = e.Graphics;
                GraphicsState gs = g.Save();
                if (Math.Abs(sxScale - 1.0f) > 0.001f || Math.Abs(syScale - 1.0f) > 0.001f)
                {
                    g.ScaleTransform(sxScale, syScale);
                }
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

                // Icon box
                Rectangle iconBox = new Rectangle(13, 8, 26, 26);
                UiDraw.FillRoundRect(g, _pal.BlueBg, iconBox, 7);
                UiDraw.DrawRoundRect(g, _pal.BlueBorder, iconBox, 7, 1.0f);
                if (_appIcon != null)
                {
                    g.DrawIcon(_appIcon, new Rectangle(17, 12, 18, 18));
                }

                // Title text
                using (SolidBrush br = new SolidBrush(_pal.Text))
                {
                    g.DrawString(UiText.MainWindowTitle, _fTitle, br, 46, 12);
                }

                // Process pill badge ("generalszh.exe") positioned dynamically after title
                int badgeX = Math.Max(216, (int)Math.Ceiling(46 + g.MeasureString(UiText.MainWindowTitle, _fTitle).Width + 10));
                Rectangle badge = new Rectangle(badgeX, 10, 106, 22);
                UiDraw.FillRoundRect(g, _pal.Surface2, badge, 5);
                UiDraw.DrawRoundRect(g, _pal.Border, badge, 5, 1.0f);
                using (SolidBrush brMut = new SolidBrush(_pal.TextMuted))
                {
                    StringFormat sf = new StringFormat();
                    sf.Alignment = StringAlignment.Center;
                    sf.LineAlignment = StringAlignment.Center;
                    g.DrawString("generalszh.exe", _fMono, brMut, badge, sf);
                }

                using (Pen borderPen = new Pen(_pal.Border))
                {
                    g.DrawLine(borderPen, 0, dh - 1, dw, dh - 1);
                }
                g.Restore(gs);
            };
            Controls.Add(_titleBar);

            // Theme selector inside titlebar, slightly right of title/process badge (暗色 | 亮色 | 跟随系统)
            _segTheme = new SegmentedControl();
            _segTheme.Items = UiText.ThemeItems;
            _segTheme.SelectedIndex = 2; // Follow System default
            _segTheme.Location = new Point(416, 8);
            _segTheme.Size = new Size(192, 26);
            _segTheme.SelectedIndexChanged += delegate
            {
                if (_segTheme.SelectedIndex == 0) ApplyTheme(ThemeMode.Dark);
                else if (_segTheme.SelectedIndex == 1) ApplyTheme(ThemeMode.Light);
                else ApplyTheme(ThemeMode.FollowSystem);
            };
            _titleBar.Controls.Add(_segTheme);

            // Titlebar window buttons: ?, -, x
            ActionControl btnHelpTop = new ActionControl();
            btnHelpTop.Location = new Point(_titleBar.Width - 102, 7);
            btnHelpTop.Size = new Size(28, 28);
            btnHelpTop.PaintHandler = delegate(Graphics g, ThemePalette pal, Rectangle r, bool hover, bool pressed)
            {
                if (hover) UiDraw.FillRoundRect(g, pal.SurfaceHover, r, 6);
                using (Pen p = new Pen(hover ? pal.Text : pal.TextMuted, 1.4f))
                {
                    g.DrawEllipse(p, r.X + 7, r.Y + 7, 14, 14);
                }
                using (SolidBrush br = new SolidBrush(hover ? pal.Text : pal.TextMuted))
                {
                    StringFormat sf = new StringFormat();
                    sf.Alignment = StringAlignment.Center;
                    sf.LineAlignment = StringAlignment.Center;
                    g.DrawString("?", new Font("Segoe UI", 8.5f, FontStyle.Bold), br, r, sf);
                }
            };
            btnHelpTop.Click += delegate { ShowHelpDialog(); };
            _titleBar.Controls.Add(btnHelpTop);

            ActionControl btnMin = new ActionControl();
            btnMin.Location = new Point(_titleBar.Width - 69, 7);
            btnMin.Size = new Size(28, 28);
            btnMin.PaintHandler = delegate(Graphics g, ThemePalette pal, Rectangle r, bool hover, bool pressed)
            {
                if (hover) UiDraw.FillRoundRect(g, pal.SurfaceHover, r, 6);
                using (Pen p = new Pen(hover ? pal.Text : pal.TextMuted, 1.6f))
                {
                    g.DrawLine(p, r.X + 9, r.Y + 14, r.Right - 9, r.Y + 14);
                }
            };
            btnMin.Click += delegate { WindowState = FormWindowState.Minimized; };
            _titleBar.Controls.Add(btnMin);

            ActionControl btnClose = new ActionControl();
            btnClose.Location = new Point(_titleBar.Width - 36, 7);
            btnClose.Size = new Size(28, 28);
            btnClose.PaintHandler = delegate(Graphics g, ThemePalette pal, Rectangle r, bool hover, bool pressed)
            {
                if (hover) UiDraw.FillRoundRect(g, pal.RedBg, r, 6);
                using (Pen p = new Pen(hover ? pal.RedText : pal.TextMuted, 1.6f))
                {
                    g.DrawLine(p, r.X + 9, r.Y + 9, r.Right - 9, r.Bottom - 9);
                    g.DrawLine(p, r.Right - 9, r.Y + 9, r.X + 9, r.Bottom - 9);
                }
            };
            btnClose.Click += delegate { Close(); };
            _titleBar.Controls.Add(btnClose);

            // Top Status Ribbon (y=55, h=40)
            _statusCard = new SurfaceBox();
            _statusCard.Location = new Point(14, 55);
            _statusCard.Size = new Size(762, 40);
            _statusCard.PaintOverlay = PaintStatusCard;
            Controls.Add(_statusCard);

            // LEFT COLUMN (x=14, w=434)
            // Card 1: 单位修改 (y=106, h=158)
            _cardUnit = new SurfaceBox();
            _cardUnit.Location = new Point(14, 106);
            _cardUnit.Size = new Size(434, 158);
            _cardUnit.PaintOverlay = delegate(Graphics g, ThemePalette pal, Rectangle r)
            {
                DrawModuleHeader(g, pal, r, pal.AccentBlue, UiText.CardUnitTitle, UiText.CardUnitSub);
            };
            Controls.Add(_cardUnit);

            _btnClearTracked = new ActionControl();
            _btnClearTracked.Location = new Point(312, 6);
            _btnClearTracked.Size = new Size(110, 22);
            _btnClearTracked.PaintHandler = delegate(Graphics g, ThemePalette pal, Rectangle r, bool hover, bool pressed)
            {
                UiDraw.FillRoundRect(g, hover ? pal.SurfaceHover : pal.Surface2, r, 6);
                UiDraw.DrawRoundRect(g, pal.Border, r, 6, 1.0f);
                int total = _backend.InvincibleCount + _backend.AmmoTrackedCount;
                string txt = string.Format(UiText.BtnClearTrackedFmt, total);
                using (SolidBrush br = new SolidBrush(pal.TextMuted))
                {
                    StringFormat sf = new StringFormat();
                    sf.Alignment = StringAlignment.Center;
                    sf.LineAlignment = StringAlignment.Center;
                    g.DrawString(txt, _fSub, br, r, sf);
                }
            };
            _btnClearTracked.Click += delegate
            {
                if (!_backend.IsAttached)
                {
                    SetMessage(UiText.MsgNeedAttach, true);
                    _sound.PlayWarn();
                    return;
                }
                _backend.ClearTrackedObjects();
                SetMessage(UiText.MsgClearedTracked, false);
                _sound.PlayDisable();
                _btnClearTracked.Invalidate();
            };
            _cardUnit.Controls.Add(_btnClearTracked);

            ActionControl btnF1 = new ActionControl();
            btnF1.Location = new Point(12, 44);
            btnF1.Size = new Size(201, 56);
            btnF1.PaintHandler = delegate(Graphics g, ThemePalette pal, Rectangle r, bool hover, bool pressed)
            {
                UiDraw.FillRoundRect(g, hover ? pal.BlueBgHover : pal.BlueBg, r, 10);
                UiDraw.DrawRoundRect(g, pal.BlueBorder, r, 10, 1.0f);
                int kw;
                UiDraw.DrawKeyCap(g, pal, _fMono, "F1", 12, 10, 26, 20, out kw);
                using (SolidBrush brT = new SolidBrush(pal.BlueText))
                using (SolidBrush brS = new SolidBrush(pal.TextMuted))
                {
                    g.DrawString(UiText.F1Title, _fBtnBig, brT, 12 + kw + 8, 10);
                    g.DrawString(UiText.F1Sub, _fSub, brS, 12, 35);
                }
                // Shield + icon
                using (Pen p = new Pen(pal.BlueText, 1.5f))
                {
                    int ix = r.Right - 24;
                    int iy = 18;
                    g.DrawPolygon(p, new Point[]
                    {
                        new Point(ix + 7, iy),
                        new Point(ix + 14, iy + 3),
                        new Point(ix + 13, iy + 11),
                        new Point(ix + 7, iy + 16),
                        new Point(ix + 1, iy + 11),
                        new Point(ix, iy + 3)
                    });
                    g.DrawLine(p, ix + 7, iy + 5, ix + 7, iy + 11);
                    g.DrawLine(p, ix + 4, iy + 8, ix + 10, iy + 8);
                }
            };
            btnF1.Click += delegate { TriggerF1(); };
            _cardUnit.Controls.Add(btnF1);

            ActionControl btnF2 = new ActionControl();
            btnF2.Location = new Point(221, 44);
            btnF2.Size = new Size(201, 56);
            btnF2.PaintHandler = delegate(Graphics g, ThemePalette pal, Rectangle r, bool hover, bool pressed)
            {
                UiDraw.FillRoundRect(g, hover ? pal.RedBgHover : pal.RedBg, r, 10);
                UiDraw.DrawRoundRect(g, pal.RedBorder, r, 10, 1.0f);
                int kw;
                UiDraw.DrawKeyCap(g, pal, _fMono, "F2", 12, 10, 26, 20, out kw);
                using (SolidBrush brT = new SolidBrush(pal.RedText))
                using (SolidBrush brS = new SolidBrush(pal.TextMuted))
                {
                    g.DrawString(UiText.F2Title, _fBtnBig, brT, 12 + kw + 8, 10);
                    g.DrawString(UiText.F2Sub, _fSub, brS, 12, 35);
                }
                // Crosshair icon
                using (Pen p = new Pen(pal.RedText, 1.5f))
                {
                    int cx = r.Right - 17;
                    int cy = 26;
                    g.DrawEllipse(p, cx - 7, cy - 7, 14, 14);
                    g.DrawLine(p, cx, cy - 9, cx, cy - 4);
                    g.DrawLine(p, cx, cy + 4, cx, cy + 9);
                    g.DrawLine(p, cx - 9, cy, cx - 4, cy);
                    g.DrawLine(p, cx + 4, cy, cx + 9, cy);
                }
            };
            btnF2.Click += delegate { TriggerF2(); };
            _cardUnit.Controls.Add(btnF2);

            AddSingleUnitChip("[", UiText.ChipGodMode, 12, 114, 131, delegate
            {
                if (!EnsureSubHotkeyEnabledForClick()) return;
                TriggerSingleUnit(true, false, false, "[", UiText.ChipGodMode);
            });

            AddSingleUnitChip("\\", UiText.ChipInfAmmo, 151, 114, 131, delegate
            {
                if (!EnsureSubHotkeyEnabledForClick()) return;
                TriggerSingleUnit(false, true, false, "\\", UiText.ChipInfAmmo);
            });

            AddSingleUnitChip("P", UiText.ChipFastRank, 290, 114, 132, delegate
            {
                if (!EnsureSubHotkeyEnabledForClick()) return;
                TriggerSingleUnit(false, false, true, "P", UiText.ChipFastRankDesc);
            });

            // Card 2: 将军与资源 (y=274, h=238 -> bottom=512)
            _cardGen = new SurfaceBox();
            _cardGen.Location = new Point(14, 274);
            _cardGen.Size = new Size(434, 238);
            _cardGen.PaintOverlay = delegate(Graphics g, ThemePalette pal, Rectangle r)
            {
                DrawModuleHeader(g, pal, r, pal.AccentAmber, UiText.CardGenTitle, null, UiText.CardGenRightHint);
            };
            Controls.Add(_cardGen);

            // F5 Neutral Hero Card
            ActionControl btnF5 = new ActionControl();
            btnF5.Location = new Point(12, 46);
            btnF5.Size = new Size(410, 60);
            btnF5.PaintHandler = delegate(Graphics g, ThemePalette pal, Rectangle r, bool hover, bool pressed)
            {
                UiDraw.FillRoundRect(g, hover ? pal.SurfaceHover : pal.Surface2, r, 10);
                UiDraw.DrawRoundRect(g, pal.BorderStrong, r, 10, 1.0f);
                int kw;
                UiDraw.DrawKeyCap(g, pal, _fMono, "F5", 12, 7, 26, 20, out kw);
                using (SolidBrush br = new SolidBrush(pal.Text))
                {
                    g.DrawString(UiText.F5Title, _fBtnBig, br, 12 + kw + 8, 7);
                }

                string[] tags = UiText.GenComboTags;
                int tx = 12;
                for (int i = 0; i < tags.Length; i++)
                {
                    SizeF sz = g.MeasureString(tags[i], _fSub);
                    int tw = (int)Math.Ceiling(sz.Width) + 12;
                    Rectangle tr = new Rectangle(tx, 32, tw, 19);
                    UiDraw.FillRoundRect(g, pal.Surface, tr, 5);
                    UiDraw.DrawRoundRect(g, pal.Border, tr, 5, 1.0f);
                    using (SolidBrush brTag = new SolidBrush(pal.TextMuted))
                    {
                        StringFormat sf = new StringFormat();
                        sf.Alignment = StringAlignment.Center;
                        sf.LineAlignment = StringAlignment.Center;
                        g.DrawString(tags[i], _fSub, brTag, tr, sf);
                    }
                    tx += tw + 6;
                }
            };
            btnF5.Click += delegate { TriggerF5(); };
            _cardGen.Controls.Add(btnF5);

            // Split Subpanels: 资源 & 军衔
            SurfaceBox subRes = new SurfaceBox();
            subRes.UseCardShadowBg = false;
            subRes.CornerRadius = 10;
            subRes.Location = new Point(12, 116);
            subRes.Size = new Size(200, 110);
            subRes.PaintOverlay = delegate(Graphics g, ThemePalette pal, Rectangle r)
            {
                using (SolidBrush br = new SolidBrush(pal.Text))
                using (SolidBrush brDim = new SolidBrush(pal.TextDim))
                {
                    g.DrawString(UiText.SubResTitle, _fBodyBold, br, 10, 8);
                    StringFormat sf = new StringFormat();
                    sf.Alignment = StringAlignment.Far;
                    g.DrawString(UiText.SubResRight, _fSub, brDim, r.Width - 10, 9, sf);
                }
            };
            _cardGen.Controls.Add(subRes);

            AddSplitSubButton(subRes, ";", UiText.BtnAddMoneyTitle, UiText.BtnAddMoneyTag, 8, 34, 184, delegate
            {
                if (!EnsureSubHotkeyEnabledForClick()) return;
                TriggerAddMoney();
            });

            _btnInfPowerRow = new ActionControl();
            _btnInfPowerRow.Location = new Point(8, 71);
            _btnInfPowerRow.Size = new Size(184, 27);
            _btnInfPowerRow.PaintHandler = delegate(Graphics g, ThemePalette pal, Rectangle r, bool hover, bool pressed)
            {
                UiDraw.FillRoundRect(g, hover ? pal.SurfaceHover : pal.Surface, r, 7);
                UiDraw.DrawRoundRect(g, hover ? pal.BorderStrong : pal.Border, r, 7, 1.0f);
                int kw;
                UiDraw.DrawKeyCap(g, pal, _fMono, "'", 7, 4, 22, 19, out kw);
                using (SolidBrush br = new SolidBrush(pal.Text))
                {
                    g.DrawString(UiText.BtnInfPowerTitle, _fBody, br, 7 + kw + 7, 5);
                }
                UiDraw.DrawSwitch(g, pal, new Rectangle(r.Width - 42, 4, 34, 19), _backend.LockEnergy);
            };
            _btnInfPowerRow.Click += delegate
            {
                if (!EnsureSubHotkeyEnabledForClick()) return;
                ToggleLockEnergy();
            };
            subRes.Controls.Add(_btnInfPowerRow);

            SurfaceBox subRank = new SurfaceBox();
            subRank.UseCardShadowBg = false;
            subRank.CornerRadius = 10;
            subRank.Location = new Point(222, 116);
            subRank.Size = new Size(200, 110);
            subRank.PaintOverlay = delegate(Graphics g, ThemePalette pal, Rectangle r)
            {
                using (SolidBrush br = new SolidBrush(pal.Text))
                using (SolidBrush brDim = new SolidBrush(pal.TextDim))
                {
                    g.DrawString(UiText.SubRankTitle, _fBodyBold, br, 10, 8);
                    StringFormat sf = new StringFormat();
                    sf.Alignment = StringAlignment.Far;
                    g.DrawString(UiText.SubRankRight, _fSub, brDim, r.Width - 10, 9, sf);
                }
            };
            _cardGen.Controls.Add(subRank);

            AddSplitSubButton(subRank, ",", UiText.BtnFiveStarTitle, null, 8, 34, 184, delegate
            {
                if (!EnsureSubHotkeyEnabledForClick()) return;
                TriggerFiveStar();
            });

            AddSplitSubButton(subRank, ".", UiText.BtnGenPtsTitle, null, 8, 71, 184, delegate
            {
                if (!EnsureSubHotkeyEnabledForClick()) return;
                TriggerGeneralPoints();
            });

            // RIGHT COLUMN (x=460, w=316)
            // Top Card: 全局开关 (y=106, h=318 -> 5 compact rows)
            _cardGlobal = new SurfaceBox();
            _cardGlobal.Location = new Point(460, 106);
            _cardGlobal.Size = new Size(316, 318);
            _cardGlobal.PaintOverlay = delegate(Graphics g, ThemePalette pal, Rectangle r)
            {
                DrawModuleHeader(g, pal, r, pal.AccentEmerald, UiText.CardGlobalTitle, null, UiText.CardGlobalRightHint);
                // Scope sub-bar background (y=41, h=34)
                Rectangle scopeBox = new Rectangle(10, 41, r.Width - 20, 34);
                UiDraw.FillRoundRect(g, pal.Surface2, scopeBox, 8);
                UiDraw.DrawRoundRect(g, pal.Border, scopeBox, 8, 1.0f);

                int kw;
                UiDraw.DrawKeyCap(g, pal, _fMono, "Shift+M", scopeBox.X + 8, scopeBox.Y + 7, 56, 20, out kw);
                using (SolidBrush br = new SolidBrush(pal.TextMuted))
                {
                    g.DrawString(UiText.ScopeLabel, _fBodyBold, br, scopeBox.X + 8 + kw + 8, scopeBox.Y + 9);
                }

                // Dividers between 5 global toggle rows
                using (Pen pen = new Pen(pal.Border))
                {
                    g.DrawLine(pen, 0, 82, r.Width, 82);
                    g.DrawLine(pen, 0, 129, r.Width, 129);
                    g.DrawLine(pen, 0, 176, r.Width, 176);
                    g.DrawLine(pen, 0, 223, r.Width, 223);
                    g.DrawLine(pen, 0, 270, r.Width, 270);
                }
            };
            Controls.Add(_cardGlobal);

            _segScope = new SegmentedControl();
            _segScope.Items = UiText.ScopeItems;
            _segScope.SelectedIndex = 0; // Self default
            _segScope.AccentActiveAmber = true;
            _segScope.Location = new Point(198, 45);
            _segScope.Size = new Size(100, 26);
            _segScope.SelectedIndexChanged += delegate
            {
                bool selfOnly = (_segScope.SelectedIndex == 0);
                _backend.SelfOnlyScope = selfOnly;
                SetMessage(selfOnly ? UiText.ScopeSelfMsg : UiText.ScopeAllMsg, false);
                _sound.PlayEnable();
            };
            _cardGlobal.Controls.Add(_segScope);

            _rowFastBuild = AddGlobalSwitchRow("F3", UiText.RowF3Title, UiText.RowF3Sub, 83,
                delegate { return _backend.FastBuildEnabled; },
                delegate { ToggleFastBuild(); });

            _rowInfAmmo = AddGlobalSwitchRow("F4", UiText.RowF4Title, UiText.RowF4Sub, 130,
                delegate { return _backend.AmmoPatchEnabled; },
                delegate { ToggleAmmoPatch(); });

            _rowRevealMap = AddGlobalSwitchRow("F6", UiText.RowF6Title, UiText.RowF6Sub, 177,
                delegate { return _backend.RevealMapEnabled; },
                delegate { ToggleRevealMap(); });

            _rowRevealStealth = AddGlobalSwitchRow("F7", UiText.RowF7Title, UiText.RowF7Sub, 224,
                delegate { return _backend.RevealStealthEnabled; },
                delegate { ToggleRevealStealth(); });

            _rowFastProd = AddGlobalSwitchRow("Shift+F/S", UiText.RowProdTitle, UiText.RowProdSub, 271,
                delegate { return _backend.ProductionPatchEnabled; },
                delegate { ToggleProductionPatch(); });

            // Bottom-Right Gap Controls Card (x=460, y=434, w=316, h=78 -> flush with bottom 512)
            _cardBottomRight = new SurfaceBox();
            _cardBottomRight.Location = new Point(460, 434);
            _cardBottomRight.Size = new Size(316, 78);
            Controls.Add(_cardBottomRight);

            _chkSubHotkeys = new CustomCheck();
            _chkSubHotkeys.Text = UiText.ChkSubHotkeys;
            _chkSubHotkeys.Checked = true;
            _chkSubHotkeys.Location = new Point(12, 10);
            _chkSubHotkeys.Size = new Size(168, 22);
            _chkSubHotkeys.CheckedChanged += delegate
            {
                SetMessage(_chkSubHotkeys.Checked ? UiText.ChkSubHotkeysOn : UiText.ChkSubHotkeysOff, false);
                if (_chkSubHotkeys.Checked) _sound.PlayEnable(); else _sound.PlayDisable();
            };
            _cardBottomRight.Controls.Add(_chkSubHotkeys);

            _chkSoundFeedback = new CustomCheck();
            _chkSoundFeedback.Text = UiText.ChkSound;
            _chkSoundFeedback.Checked = true;
            _chkSoundFeedback.Location = new Point(188, 10);
            _chkSoundFeedback.Size = new Size(116, 22);
            _chkSoundFeedback.CheckedChanged += delegate
            {
                _sound.Enabled = _chkSoundFeedback.Checked;
                SetMessage(_sound.Enabled ? UiText.ChkSoundOn : UiText.ChkSoundOff, false);
                if (_sound.Enabled) _sound.PlayEnable();
            };
            _cardBottomRight.Controls.Add(_chkSoundFeedback);

            _btnRestoreAll = new ActionControl();
            _btnRestoreAll.Location = new Point(12, 39);
            _btnRestoreAll.Size = new Size(292, 30);
            _btnRestoreAll.PaintHandler = delegate(Graphics g, ThemePalette pal, Rectangle r, bool hover, bool pressed)
            {
                UiDraw.FillRoundRect(g, hover ? pal.RedBgHover : pal.RedBg, r, 8);
                UiDraw.DrawRoundRect(g, pal.RedBorder, r, 8, 1.0f);
                using (SolidBrush br = new SolidBrush(pal.RedText))
                {
                    StringFormat sf = new StringFormat();
                    sf.Alignment = StringAlignment.Center;
                    sf.LineAlignment = StringAlignment.Center;
                    g.DrawString(UiText.BtnRestoreAll, _fBodyBold, br, r, sf);
                }
            };
            _btnRestoreAll.Click += delegate
            {
                if (!_backend.IsAttached)
                {
                    SetMessage(UiText.MsgRestoreNeedAttach, true);
                    _sound.PlayWarn();
                    return;
                }
                _backend.RestoreAll(false);
                RefreshSwitches();
                SetMessage(UiText.MsgRestoredAll, false);
                _sound.PlayDisable();
            };
            _cardBottomRight.Controls.Add(_btnRestoreAll);

            // Slim Bottom Status Bar (y=520, h=27)
            _bottomBar = new EdgePanel();
            _bottomBar.Location = new Point(1, 520);
            _bottomBar.Size = new Size(ClientSize.Width - 2, 27);
            _bottomBar.Paint += delegate(object sender, PaintEventArgs e)
            {
                int dw = _bottomBar.DesignWidth > 0 ? _bottomBar.DesignWidth : _bottomBar.Width;
                int dh = _bottomBar.DesignHeight > 0 ? _bottomBar.DesignHeight : _bottomBar.Height;
                float sxScale = dw > 0 ? _bottomBar.Width / (float)dw : 1.0f;
                float syScale = dh > 0 ? _bottomBar.Height / (float)dh : 1.0f;

                Graphics g = e.Graphics;
                GraphicsState gs = g.Save();
                if (Math.Abs(sxScale - 1.0f) > 0.001f || Math.Abs(syScale - 1.0f) > 0.001f)
                {
                    g.ScaleTransform(sxScale, syScale);
                }
                g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
                using (Pen pen = new Pen(_pal.Border))
                {
                    g.DrawLine(pen, 0, 0, dw, 0);
                }
                Color msgCol = _footerIsWarn ? _pal.AmberText : _pal.TextMuted;
                using (SolidBrush br = new SolidBrush(msgCol))
                {
                    g.DrawString(_footerMsg, _fSub, br, 14, 6);
                }
                int sigCount = (_attached && _backend.Signatures != null) ? _backend.Signatures.ResolvedCount : 15;
                string rightText = _attached ? string.Format(UiText.BottomRightReadyFmt, sigCount) : UiText.BottomRightWaiting;
                using (SolidBrush brR = new SolidBrush(_attached ? _pal.GreenText : _pal.TextDim))
                {
                    StringFormat sf = new StringFormat();
                    sf.Alignment = StringAlignment.Far;
                    g.DrawString(rightText, _fSub, brR, dw - 14, 6, sf);
                }
                // Subtle bottom-right resize grip indicator
                using (Pen gp = new Pen(_pal.BorderStrong, 1.1f))
                {
                    g.DrawLine(gp, dw - 8, dh - 2, dw - 2, dh - 8);
                    g.DrawLine(gp, dw - 4, dh - 2, dw - 2, dh - 4);
                }
                g.Restore(gs);
            };
            Controls.Add(_bottomBar);
        }

        private void AddSingleUnitChip(string key, string label, int x, int y, int w, EventHandler onClick)
        {
            ActionControl chip = new ActionControl();
            chip.Location = new Point(x, y);
            chip.Size = new Size(w, 30);
            chip.PaintHandler = delegate(Graphics g, ThemePalette pal, Rectangle r, bool hover, bool pressed)
            {
                UiDraw.FillRoundRect(g, hover ? pal.SurfaceHover : pal.Surface2, r, 8);
                UiDraw.DrawRoundRect(g, hover ? pal.BorderStrong : pal.Border, r, 8, 1.0f);
                int kw;
                UiDraw.DrawKeyCap(g, pal, _fMono, key, 8, 5, 22, 20, out kw);
                using (SolidBrush br = new SolidBrush(pal.Text))
                {
                    g.DrawString(label, _fBody, br, 8 + kw + 7, 7);
                }
            };
            chip.Click += onClick;
            _cardUnit.Controls.Add(chip);
        }

        private void AddSplitSubButton(SurfaceBox parent, string key, string label, string rightTag, int x, int y, int w, EventHandler onClick)
        {
            ActionControl btn = new ActionControl();
            btn.Location = new Point(x, y);
            btn.Size = new Size(w, 27);
            btn.PaintHandler = delegate(Graphics g, ThemePalette pal, Rectangle r, bool hover, bool pressed)
            {
                UiDraw.FillRoundRect(g, hover ? pal.SurfaceHover : pal.Surface, r, 7);
                UiDraw.DrawRoundRect(g, hover ? pal.BorderStrong : pal.Border, r, 7, 1.0f);
                int kw;
                UiDraw.DrawKeyCap(g, pal, _fMono, key, 7, 4, 22, 19, out kw);
                using (SolidBrush br = new SolidBrush(pal.Text))
                {
                    g.DrawString(label, _fBody, br, 7 + kw + 7, 5);
                }
                if (!string.IsNullOrEmpty(rightTag))
                {
                    using (SolidBrush brDim = new SolidBrush(pal.TextDim))
                    {
                        StringFormat sf = new StringFormat();
                        sf.Alignment = StringAlignment.Far;
                        g.DrawString(rightTag, _fSub, brDim, r.Width - 8, 6, sf);
                    }
                }
            };
            btn.Click += onClick;
            parent.Controls.Add(btn);
        }

        private ActionControl AddGlobalSwitchRow(string hotkey, string title, string sub, int y, Func<bool> getOn, EventHandler onClick)
        {
            ActionControl row = new ActionControl();
            row.Location = new Point(1, y);
            row.Size = new Size(314, 46);
            row.PaintHandler = delegate(Graphics g, ThemePalette pal, Rectangle r, bool hover, bool pressed)
            {
                if (hover)
                {
                    using (SolidBrush brBg = new SolidBrush(pal.Surface2))
                    {
                        g.FillRectangle(brBg, r);
                    }
                }
                int kw;
                UiDraw.DrawKeyCap(g, pal, _fMono, hotkey, 11, 12, 28, 21, out kw);
                int tx = 11 + kw + 9;
                using (SolidBrush brT = new SolidBrush(pal.Text))
                using (SolidBrush brS = new SolidBrush(pal.TextDim))
                {
                    g.DrawString(title, _fBodyBold, brT, tx, 6);
                    g.DrawString(sub, _fSub, brS, tx, 24);
                }
                UiDraw.DrawSwitch(g, pal, new Rectangle(r.Width - 51, 12, 40, 21), getOn());
            };
            row.Click += onClick;
            _cardGlobal.Controls.Add(row);
            return row;
        }

        private void DrawModuleHeader(Graphics g, ThemePalette pal, Rectangle r, Color accent, string title, string subLeft, string rightHint = null)
        {
            Rectangle hdr = new Rectangle(1, 1, r.Width - 2, 33);
            using (GraphicsPath path = new GraphicsPath())
            {
                int d = 18;
                path.AddArc(hdr.X, hdr.Y, d, d, 180, 90);
                path.AddArc(hdr.Right - d, hdr.Y, d, d, 270, 90);
                path.AddLine(hdr.Right, hdr.Bottom, hdr.X, hdr.Bottom);
                path.CloseFigure();
                using (SolidBrush br = new SolidBrush(pal.ModuleHeader)) g.FillPath(br, path);
            }
            using (Pen pen = new Pen(pal.Border))
            {
                g.DrawLine(pen, 1, 34, r.Width - 2, 34);
            }
            UiDraw.FillRoundRect(g, accent, new Rectangle(12, 9, 3, 16), 2);
            using (SolidBrush brT = new SolidBrush(pal.Text))
            {
                g.DrawString(title, _fHead, brT, 21, 9);
            }
            if (!string.IsNullOrEmpty(subLeft))
            {
                SizeF sz = g.MeasureString(title, _fHead);
                using (SolidBrush brD = new SolidBrush(pal.TextDim))
                {
                    g.DrawString(subLeft, _fSub, brD, 25 + sz.Width, 10);
                }
            }
            if (!string.IsNullOrEmpty(rightHint))
            {
                using (SolidBrush brD = new SolidBrush(pal.TextDim))
                {
                    StringFormat sf = new StringFormat();
                    sf.Alignment = StringAlignment.Far;
                    g.DrawString(rightHint, _fSub, brD, r.Width - 12, 10, sf);
                }
            }
        }

        private void PaintStatusCard(Graphics g, ThemePalette pal, Rectangle r)
        {
            Color redAccent = pal.IsDark ? Color.FromArgb(248, 113, 113) : pal.RedText;
            bool isBadExe = !_attached && (_attachFail == GameTrainerBackend.AttachFailureReason.OriginalExeDetected || _attachFail == GameTrainerBackend.AttachFailureReason.IncompatibleZhExe);

            Color dotColor = _attached ? pal.AccentEmerald : (isBadExe ? redAccent : pal.AccentAmber);
            Color textColor = _attached ? pal.GreenText : (isBadExe ? redAccent : pal.AmberText);
            using (SolidBrush dotBr = new SolidBrush(dotColor))
            {
                g.FillEllipse(dotBr, 14, 15, 10, 10);
            }

            string statusText;
            if (_attached)
            {
                statusText = _inMatch ? UiText.StatusAttachedMatch : UiText.StatusAttachedMenu;
            }
            else if (_attachFail == GameTrainerBackend.AttachFailureReason.OriginalExeDetected)
            {
                string exeName = string.IsNullOrEmpty(_detectedExeName) ? "Generals.exe" : _detectedExeName;
                statusText = string.Format(UiText.StatusOrigExeFmt, exeName);
            }
            else if (_attachFail == GameTrainerBackend.AttachFailureReason.IncompatibleZhExe)
            {
                statusText = UiText.StatusIncompatZh;
            }
            else
            {
                statusText = UiText.StatusWaiting;
            }

            using (SolidBrush brTxt = new SolidBrush(textColor))
            {
                g.DrawString(statusText, _fBodyBold, brTxt, 30, 12);
            }

            if (_attached && _inMatch)
            {
                int rx = r.Width - 12;
                string rankStars = new string('★', Math.Max(0, Math.Min(5, _liveRank))) + new string('☆', Math.Max(0, 5 - Math.Max(0, Math.Min(5, _liveRank))));
                string rankText = string.Format(UiText.PillRankValFmt, rankStars, _livePts);
                string powerText = _backend.LockEnergy ? UiText.PillPowerLocked : string.Format("{0:+0;-0;0}", _liveProd - _liveCons);
                string moneyText = string.Format("${0:N0}", _liveMoney);

                rx -= DrawTelemetryPill(g, pal, rx, UiText.PillRankLabel, rankText, pal.GoldText, _fBodyBold) + 8;
                rx -= DrawTelemetryPill(g, pal, rx, UiText.PillPowerLabel, powerText, pal.Text, _fMono) + 8;
                DrawTelemetryPill(g, pal, rx, UiText.PillMoneyLabel, moneyText, pal.Text, _fMono);
            }
            else
            {
                string hint;
                Color pillBg;
                Color pillBorder;
                Color pillText;
                if (_attached)
                {
                    hint = UiText.HintAttachedMenu;
                    pillBg = pal.AmberBg;
                    pillBorder = pal.AmberBorder;
                    pillText = pal.AmberText;
                }
                else if (_attachFail == GameTrainerBackend.AttachFailureReason.OriginalExeDetected)
                {
                    hint = UiText.HintOrigExe;
                    pillBg = pal.RedBg;
                    pillBorder = pal.RedBorder;
                    pillText = redAccent;
                }
                else if (_attachFail == GameTrainerBackend.AttachFailureReason.IncompatibleZhExe)
                {
                    hint = UiText.HintIncompatZh;
                    pillBg = pal.RedBg;
                    pillBorder = pal.RedBorder;
                    pillText = redAccent;
                }
                else
                {
                    hint = UiText.HintWaiting;
                    pillBg = pal.AmberBg;
                    pillBorder = pal.AmberBorder;
                    pillText = pal.AmberText;
                }

                SizeF sz = g.MeasureString(hint, _fSub);
                int pw = (int)Math.Ceiling(sz.Width) + 20;
                Rectangle pill = new Rectangle(r.Width - 12 - pw, 8, pw, 24);
                UiDraw.FillRoundRect(g, pillBg, pill, 7);
                UiDraw.DrawRoundRect(g, pillBorder, pill, 7, 1.0f);
                using (SolidBrush brH = new SolidBrush(pillText))
                {
                    StringFormat sf = new StringFormat();
                    sf.Alignment = StringAlignment.Center;
                    sf.LineAlignment = StringAlignment.Center;
                    g.DrawString(hint, _fSub, brH, pill, sf);
                }
            }
        }

        private int DrawTelemetryPill(Graphics g, ThemePalette pal, int rightX, string label, string val, Color valColor, Font valFont)
        {
            SizeF sl = g.MeasureString(label, _fSub);
            SizeF sv = g.MeasureString(val, valFont);
            int pw = (int)Math.Ceiling(sl.Width + sv.Width) + 24;
            Rectangle pill = new Rectangle(rightX - pw, 8, pw, 24);
            UiDraw.FillRoundRect(g, pal.Surface2, pill, 7);
            UiDraw.DrawRoundRect(g, pal.Border, pill, 7, 1.0f);
            using (SolidBrush brL = new SolidBrush(pal.TextDim))
            using (SolidBrush brV = new SolidBrush(valColor))
            {
                g.DrawString(label, _fSub, brL, pill.X + 9, pill.Y + 5);
                g.DrawString(val, valFont, brV, pill.X + 13 + sl.Width, pill.Y + 4);
            }
            return pw;
        }

        public void ApplyTheme(ThemeMode mode)
        {
            _themeMode = mode;
            _pal = ThemePalette.Create(mode);
            BackColor = _pal.WinBg;
            _titleBar.BackColor = _pal.Titlebar;
            _bottomBar.BackColor = _pal.Titlebar;

            // Theme selector custom active pill colors
            _segTheme.Palette = _pal;
            _segTheme.CustomActiveBg = new Color[] { _pal.BlueBgHover, _pal.BlueBgHover, _pal.BlueBgHover };
            _segTheme.CustomActiveFg = new Color[] { _pal.BlueText, _pal.BlueText, _pal.BlueText };
            _segTheme.CustomActiveBorder = new Color[] { _pal.BlueBorder, _pal.BlueBorder, _pal.BlueBorder };

            AssignPaletteRecursive(this, _pal);
            Invalidate(true);
        }

        private static void AssignPaletteRecursive(Control root, ThemePalette pal)
        {
            foreach (Control c in root.Controls)
            {
                SurfaceBox sb = c as SurfaceBox;
                if (sb != null) sb.Palette = pal;
                ActionControl ac = c as ActionControl;
                if (ac != null) ac.Palette = pal;
                SegmentedControl sc = c as SegmentedControl;
                if (sc != null) sc.Palette = pal;
                CustomCheck cc = c as CustomCheck;
                if (cc != null) cc.Palette = pal;
                if (c.HasChildren) AssignPaletteRecursive(c, pal);
            }
        }

        protected override void OnLoad(EventArgs e)
        {
            base.OnLoad(e);
            CaptureBaseLayout();
        }

        private void CaptureBaseLayout()
        {
            if (_baseClientSize.Width > 0) return;
            _baseClientSize = ClientSize;
            if (_baseClientSize.Width <= 0 || _baseClientSize.Height <= 0) return;
            CaptureControlBoundsRecursive(this);
            MinimumSize = new Size(
                (int)Math.Round(_baseClientSize.Width * 0.72),
                (int)Math.Round(_baseClientSize.Height * 0.72));
            MaximumSize = new Size(
                (int)Math.Round(_baseClientSize.Width * 2.2),
                (int)Math.Round(_baseClientSize.Height * 2.2));
        }

        private void CaptureControlBoundsRecursive(Control parent)
        {
            foreach (Control c in parent.Controls)
            {
                _baseBounds[c] = c.Bounds;
                EdgePanel ep = c as EdgePanel;
                if (ep != null) { ep.DesignWidth = c.ClientSize.Width; ep.DesignHeight = c.ClientSize.Height; }
                SurfaceBox sb = c as SurfaceBox;
                if (sb != null) { sb.DesignWidth = c.ClientSize.Width; sb.DesignHeight = c.ClientSize.Height; }
                ActionControl ac = c as ActionControl;
                if (ac != null) { ac.DesignWidth = c.ClientSize.Width; ac.DesignHeight = c.ClientSize.Height; }
                SegmentedControl sc = c as SegmentedControl;
                if (sc != null) { sc.DesignWidth = c.ClientSize.Width; sc.DesignHeight = c.ClientSize.Height; }
                CustomCheck cc = c as CustomCheck;
                if (cc != null) { cc.DesignWidth = c.ClientSize.Width; cc.DesignHeight = c.ClientSize.Height; }
                if (c.HasChildren) CaptureControlBoundsRecursive(c);
            }
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            if (_baseClientSize.Width <= 0 || WindowState == FormWindowState.Minimized) return;
            ApplyScaledLayout();
        }

        private void ApplyScaledLayout()
        {
            if (_baseClientSize.Width <= 0) return;
            float s = ClientSize.Width / (float)_baseClientSize.Width;
            if (Math.Abs(s - _uiScale) < 0.0005f && _titleBar.Width == ClientSize.Width - 2) return;
            _uiScale = s;

            SuspendLayout();
            ApplyScaledBoundsRecursive(this, s);
            Rectangle tbBase;
            if (_baseBounds.TryGetValue(_titleBar, out tbBase))
            {
                _titleBar.Bounds = new Rectangle(
                    1,
                    Math.Max(1, (int)Math.Round(tbBase.Y * s)),
                    Math.Max(10, ClientSize.Width - 2),
                    Math.Max(10, (int)Math.Round(tbBase.Height * s)));
            }
            Rectangle bbBase;
            if (_baseBounds.TryGetValue(_bottomBar, out bbBase))
            {
                int by = (int)Math.Round(bbBase.Y * s);
                _bottomBar.Bounds = new Rectangle(
                    1,
                    by,
                    Math.Max(10, ClientSize.Width - 2),
                    Math.Max(10, ClientSize.Height - 1 - by));
            }
            ResumeLayout(false);
            Invalidate(true);
        }

        private void ApplyScaledBoundsRecursive(Control parent, float scale)
        {
            foreach (Control c in parent.Controls)
            {
                Rectangle b;
                if (_baseBounds.TryGetValue(c, out b))
                {
                    c.Bounds = new Rectangle(
                        (int)Math.Round(b.X * scale),
                        (int)Math.Round(b.Y * scale),
                        Math.Max(4, (int)Math.Round(b.Width * scale)),
                        Math.Max(4, (int)Math.Round(b.Height * scale)));
                }
                if (c.HasChildren) ApplyScaledBoundsRecursive(c, scale);
            }
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == NativeMethods.WM_NCHITTEST && WindowState == FormWindowState.Normal)
            {
                long lp = m.LParam.ToInt64();
                int sx = unchecked((short)(lp & 0xFFFF));
                int sy = unchecked((short)((lp >> 16) & 0xFFFF));
                Point pt = PointToClient(new Point(sx, sy));
                const int grip = 6;
                const int corner = 12;

                bool leftEdge = pt.X <= grip;
                bool rightEdge = pt.X >= ClientSize.Width - grip;
                bool topEdge = pt.Y <= grip;
                bool bottomEdge = pt.Y >= ClientSize.Height - grip;

                if (pt.X <= corner && pt.Y <= corner) { m.Result = (IntPtr)NativeMethods.HTTOPLEFT; return; }
                if (pt.X >= ClientSize.Width - corner && pt.Y <= corner) { m.Result = (IntPtr)NativeMethods.HTTOPRIGHT; return; }
                if (pt.X <= corner && pt.Y >= ClientSize.Height - corner) { m.Result = (IntPtr)NativeMethods.HTBOTTOMLEFT; return; }
                if (pt.X >= ClientSize.Width - corner && pt.Y >= ClientSize.Height - corner) { m.Result = (IntPtr)NativeMethods.HTBOTTOMRIGHT; return; }
                if (leftEdge) { m.Result = (IntPtr)NativeMethods.HTLEFT; return; }
                if (rightEdge) { m.Result = (IntPtr)NativeMethods.HTRIGHT; return; }
                if (topEdge) { m.Result = (IntPtr)NativeMethods.HTTOP; return; }
                if (bottomEdge) { m.Result = (IntPtr)NativeMethods.HTBOTTOM; return; }
            }
            else if (m.Msg == NativeMethods.WM_SIZING && _baseClientSize.Width > 0 && _baseClientSize.Height > 0)
            {
                NativeMethods.RECT rc = (NativeMethods.RECT)Marshal.PtrToStructure(m.LParam, typeof(NativeMethods.RECT));
                double ratio = _baseClientSize.Width / (double)_baseClientSize.Height;
                int minW = MinimumSize.Width > 0 ? MinimumSize.Width : 560;
                int maxW = MaximumSize.Width > 0 ? MaximumSize.Width : 1800;
                int minH = (int)Math.Round(minW / ratio);
                int maxH = (int)Math.Round(maxW / ratio);
                int edge = m.WParam.ToInt32();

                int candW = rc.Right - rc.Left;
                int candH = rc.Bottom - rc.Top;
                int targetW;
                int targetH;

                if (edge == NativeMethods.WMSZ_LEFT || edge == NativeMethods.WMSZ_RIGHT)
                {
                    targetW = Math.Max(minW, Math.Min(maxW, candW));
                    targetH = (int)Math.Round(targetW / ratio);
                    if (edge == NativeMethods.WMSZ_LEFT) rc.Left = rc.Right - targetW;
                    else rc.Right = rc.Left + targetW;
                    rc.Bottom = rc.Top + targetH;
                }
                else if (edge == NativeMethods.WMSZ_TOP || edge == NativeMethods.WMSZ_BOTTOM)
                {
                    targetH = Math.Max(minH, Math.Min(maxH, candH));
                    targetW = (int)Math.Round(targetH * ratio);
                    if (edge == NativeMethods.WMSZ_TOP) rc.Top = rc.Bottom - targetH;
                    else rc.Bottom = rc.Top + targetH;
                    rc.Right = rc.Left + targetW;
                }
                else
                {
                    int wFromH = (int)Math.Round(candH * ratio);
                    targetW = Math.Abs(candW - Width) >= Math.Abs(wFromH - Width) ? candW : wFromH;
                    targetW = Math.Max(minW, Math.Min(maxW, targetW));
                    targetH = (int)Math.Round(targetW / ratio);

                    if (edge == NativeMethods.WMSZ_TOPLEFT)
                    {
                        rc.Left = rc.Right - targetW;
                        rc.Top = rc.Bottom - targetH;
                    }
                    else if (edge == NativeMethods.WMSZ_TOPRIGHT)
                    {
                        rc.Right = rc.Left + targetW;
                        rc.Top = rc.Bottom - targetH;
                    }
                    else if (edge == NativeMethods.WMSZ_BOTTOMLEFT)
                    {
                        rc.Left = rc.Right - targetW;
                        rc.Bottom = rc.Top + targetH;
                    }
                    else
                    {
                        rc.Right = rc.Left + targetW;
                        rc.Bottom = rc.Top + targetH;
                    }
                }

                Marshal.StructureToPtr(rc, m.LParam, true);
                m.Result = (IntPtr)1;
                return;
            }
            base.WndProc(ref m);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            Graphics g = e.Graphics;
            // Top accent bar scaled proportionally
            int barH = Math.Max(2, (int)Math.Round(3 * _uiScale));
            Rectangle topRect = new Rectangle(0, 0, Width, barH);
            using (LinearGradientBrush lg = new LinearGradientBrush(topRect, _pal.TopGradStart, _pal.TopGradEnd, 0.0f))
            {
                ColorBlend cb = new ColorBlend();
                cb.Positions = new float[] { 0.0f, 0.52f, 1.0f };
                cb.Colors = new Color[] { _pal.TopGradStart, _pal.TopGradMid, _pal.TopGradEnd };
                lg.InterpolationColors = cb;
                g.FillRectangle(lg, topRect);
            }
            using (Pen borderPen = new Pen(_pal.WinBorder))
            {
                g.DrawRectangle(borderPen, 0, 0, Width - 1, Height - 1);
            }
        }

        private void OnTimerTick(object sender, EventArgs e)
        {
            bool attached = _backend.EnsureAttached();
            if (!attached)
            {
                GameTrainerBackend.AttachFailureReason fail = _backend.AttachFailure;
                string detectedExe = _backend.DetectedUnsupportedExe ?? "";
                bool changed = _attached || _inMatch || (_attachFail != fail) || (_detectedExeName != detectedExe);
                _attached = false;
                _inMatch = false;
                _attachFail = fail;
                _detectedExeName = detectedExe;
                if (changed)
                {
                    RefreshSwitches();
                    _statusCard.Invalidate();
                    _bottomBar.Invalidate();
                }
                return;
            }

            bool attachChanged = !_attached || (_attachFail != GameTrainerBackend.AttachFailureReason.None);
            _attached = true;
            _attachFail = GameTrainerBackend.AttachFailureReason.None;
            _detectedExeName = "";
            _backend.TickMaintenance();

            uint money;
            int prod, cons, rankLevel, sciencePts, selCount;
            bool inMatch = _backend.TryReadPlayerStats(out money, out prod, out cons, out rankLevel, out sciencePts, out selCount);
            bool statsChanged = attachChanged || (_inMatch != inMatch) || (_liveMoney != money) || (_liveProd != prod) || (_liveCons != cons) || (_liveRank != rankLevel) || (_livePts != sciencePts) || (_liveSel != selCount);
            _inMatch = inMatch;
            _liveMoney = money;
            _liveProd = prod;
            _liveCons = cons;
            _liveRank = rankLevel;
            _livePts = sciencePts;
            _liveSel = selCount;

            if (statsChanged)
            {
                _statusCard.Invalidate();
                _bottomBar.Invalidate();
            }
            _btnClearTracked.Invalidate();

            if (_backend.IsGameForeground())
            {
                PollHotkeys();
            }
            else
            {
                ResetKeyStates();
            }
        }

        private bool IsKeyRising(int vk)
        {
            bool down = (NativeMethods.GetAsyncKeyState(vk) & 0x8000) != 0;
            bool prev = false;
            _prevKeys.TryGetValue(vk, out prev);
            _prevKeys[vk] = down;
            return down && !prev;
        }

        private void ResetKeyStates()
        {
            _prevKeys.Clear();
        }

        private void PollHotkeys()
        {
            bool shiftDown = (NativeMethods.GetAsyncKeyState(VK_SHIFT) & 0x8000) != 0;

            if (IsKeyRising(VK_F1)) TriggerF1();
            if (IsKeyRising(VK_F2)) TriggerF2();
            if (IsKeyRising(VK_F3)) ToggleFastBuild();
            if (IsKeyRising(VK_F4)) ToggleAmmoPatch();
            if (IsKeyRising(VK_F5)) TriggerF5();
            if (IsKeyRising(VK_F6)) ToggleRevealMap();
            if (IsKeyRising(VK_F7)) ToggleRevealStealth();

            bool fRising = IsKeyRising(VK_F);
            bool sRising = IsKeyRising(VK_S);
            bool mRising = IsKeyRising(VK_M);
            if (shiftDown && fRising)
            {
                SetProductionState(true);
            }
            else if (shiftDown && sRising)
            {
                SetProductionState(false);
            }
            if (shiftDown && mRising)
            {
                _segScope.SelectedIndex = (_segScope.SelectedIndex == 0) ? 1 : 0;
                bool selfOnly = (_segScope.SelectedIndex == 0);
                _backend.SelfOnlyScope = selfOnly;
                _segScope.Invalidate();
                SetMessage(selfOnly ? UiText.ScopeSelfMsg : UiText.ScopeAllMsg, false);
                _sound.PlayEnable();
            }

            if (!_chkSubHotkeys.Checked) return;

            if (IsKeyRising(VK_OEM_4))
            {
                TriggerSingleUnit(true, false, false, "[", UiText.ChipGodMode);
            }
            if (IsKeyRising(VK_OEM_5))
            {
                TriggerSingleUnit(false, true, false, "\\", UiText.ChipInfAmmo);
            }
            if (IsKeyRising(VK_P))
            {
                TriggerSingleUnit(false, false, true, "P", UiText.ChipFastRankDesc);
            }
            if (IsKeyRising(VK_OEM_1))
            {
                TriggerAddMoney();
            }
            if (IsKeyRising(VK_OEM_7))
            {
                ToggleLockEnergy();
            }
            if (IsKeyRising(VK_OEM_COMMA))
            {
                TriggerFiveStar();
            }
            if (IsKeyRising(VK_OEM_PERIOD))
            {
                TriggerGeneralPoints();
            }
        }

        private bool EnsureSubHotkeyEnabledForClick()
        {
            if (!_chkSubHotkeys.Checked)
            {
                SetMessage(UiText.MsgSubDisabledClick, true);
                _sound.PlayWarn();
                return false;
            }
            return true;
        }

        private void ToggleFastBuild()
        {
            bool target = !_backend.FastBuildEnabled;
            if (_backend.SetFastBuild(target))
            {
                _rowFastBuild.Invalidate();
                SetMessage(target ? UiText.MsgF3On : UiText.MsgF3Off, false);
                if (target) _sound.PlayEnable(); else _sound.PlayDisable();
            }
            else
            {
                _rowFastBuild.Invalidate();
                SetMessage(UiText.MsgF3Fail, true);
                _sound.PlayWarn();
            }
        }

        private void ToggleAmmoPatch()
        {
            bool target = !_backend.AmmoPatchEnabled;
            if (_backend.SetAmmoPatch(target))
            {
                _rowInfAmmo.Invalidate();
                SetMessage(target ? UiText.MsgF4On : UiText.MsgF4Off, false);
                if (target) _sound.PlayEnable(); else _sound.PlayDisable();
            }
            else
            {
                _rowInfAmmo.Invalidate();
                SetMessage(UiText.MsgF4Fail, true);
                _sound.PlayWarn();
            }
        }

        private void ToggleRevealMap()
        {
            bool target = !_backend.RevealMapEnabled;
            if (_backend.SetRevealMap(target))
            {
                _rowRevealMap.Invalidate();
                SetMessage(target ? UiText.MsgF6On : UiText.MsgF6Off, false);
                if (target) _sound.PlayEnable(); else _sound.PlayDisable();
            }
            else
            {
                _rowRevealMap.Invalidate();
                SetMessage(UiText.MsgF6Fail, true);
                _sound.PlayWarn();
            }
        }

        private void ToggleRevealStealth()
        {
            bool target = !_backend.RevealStealthEnabled;
            if (_backend.SetRevealStealth(target))
            {
                _rowRevealStealth.Invalidate();
                SetMessage(target ? UiText.MsgF7On : UiText.MsgF7Off, false);
                if (target) _sound.PlayEnable(); else _sound.PlayDisable();
            }
            else
            {
                _rowRevealStealth.Invalidate();
                SetMessage(UiText.MsgF7Fail, true);
                _sound.PlayWarn();
            }
        }

        private void ToggleProductionPatch()
        {
            SetProductionState(!_backend.ProductionPatchEnabled);
        }

        private void SetProductionState(bool enable)
        {
            if (_backend.SetProductionPatch(enable))
            {
                _rowFastProd.Invalidate();
                SetMessage(enable ? UiText.MsgProdOn : UiText.MsgProdOff, false);
                if (enable) _sound.PlayEnable(); else _sound.PlayDisable();
            }
            else
            {
                _rowFastProd.Invalidate();
                SetMessage(UiText.MsgProdFail, true);
                _sound.PlayWarn();
            }
        }

        private void TriggerSingleUnit(bool invincible, bool ammo, bool fastRank, string keyLabel, string actionDesc)
        {
            if (!_backend.IsAttached)
            {
                SetMessage(string.Format(UiText.MsgSingleFailFmt, keyLabel), true);
                _sound.PlayWarn();
                return;
            }
            int cnt = _backend.StrengthenSelected(invincible, ammo, fastRank);
            SetMessage(cnt > 0 ? string.Format(UiText.MsgSingleOkFmt, keyLabel, cnt, actionDesc) : string.Format(UiText.MsgSingleNoneFmt, keyLabel), cnt == 0);
            if (cnt > 0) _sound.PlayEnable(); else _sound.PlayWarn();
            _btnClearTracked.Invalidate();
        }

        private void ToggleLockEnergy()
        {
            if (!_backend.IsAttached)
            {
                _backend.LockEnergy = false;
                _btnInfPowerRow.Invalidate();
                SetMessage(UiText.MsgPowerFailAttach, true);
                _sound.PlayWarn();
                return;
            }
            uint dummyPlayer;
            if (!_backend.LockEnergy && !_backend.TryGetLocalPlayer(out dummyPlayer))
            {
                _btnInfPowerRow.Invalidate();
                SetMessage(UiText.MsgPowerFailMatch, true);
                _sound.PlayWarn();
                return;
            }
            _backend.LockEnergy = !_backend.LockEnergy;
            _btnInfPowerRow.Invalidate();
            SetMessage(_backend.LockEnergy ? UiText.MsgPowerOn : UiText.MsgPowerOff, false);
            if (_backend.LockEnergy) _sound.PlayEnable(); else _sound.PlayDisable();
        }

        private void TriggerF1()
        {
            if (!_backend.IsAttached)
            {
                SetMessage(UiText.MsgF1FailAttach, true);
                _sound.PlayWarn();
                return;
            }
            int cnt = _backend.StrengthenSelected(true, true, true);
            SetMessage(cnt > 0 ? string.Format(UiText.MsgF1OkFmt, cnt) : UiText.MsgF1None, cnt == 0);
            if (cnt > 0) _sound.PlayEnable(); else _sound.PlayWarn();
            _btnClearTracked.Invalidate();
        }

        private void TriggerF2()
        {
            if (!_backend.IsAttached)
            {
                SetMessage(UiText.MsgF2FailAttach, true);
                _sound.PlayWarn();
                return;
            }
            int cnt = _backend.WeakenSelected();
            SetMessage(cnt > 0 ? string.Format(UiText.MsgF2OkFmt, cnt) : UiText.MsgF2None, cnt == 0);
            if (cnt > 0) _sound.PlayWeaken(); else _sound.PlayWarn();
            _btnClearTracked.Invalidate();
        }

        private void TriggerF5()
        {
            if (!_backend.IsAttached)
            {
                SetMessage(UiText.MsgF5FailAttach, true);
                _sound.PlayWarn();
                return;
            }
            bool ok = _backend.ApplyGeneralCombo();
            _btnInfPowerRow.Invalidate();
            SetMessage(ok ? UiText.MsgF5Ok : UiText.MsgF5FailMatch, !ok);
            if (ok) _sound.PlayEnable(); else _sound.PlayWarn();
        }

        private void TriggerAddMoney()
        {
            if (!_backend.IsAttached)
            {
                SetMessage(UiText.MsgMoneyFailAttach, true);
                _sound.PlayWarn();
                return;
            }
            bool ok = _backend.AddMoney(GameTrainerBackend.DefaultGrantMoney);
            SetMessage(ok ? UiText.MsgMoneyOk : ("; " + UiText.MsgNeedMatch), !ok);
            if (ok) _sound.PlayEnable(); else _sound.PlayWarn();
        }

        private void TriggerFiveStar()
        {
            if (!_backend.IsAttached)
            {
                SetMessage(UiText.MsgFiveStarFailAttach, true);
                _sound.PlayWarn();
                return;
            }
            bool ok = _backend.SetMaxGeneralSkillPoints();
            SetMessage(ok ? UiText.MsgFiveStarOk : (", " + UiText.MsgNeedMatch), !ok);
            if (ok) _sound.PlayEnable(); else _sound.PlayWarn();
        }

        private void TriggerGeneralPoints()
        {
            if (!_backend.IsAttached)
            {
                SetMessage(UiText.MsgGenPtsFailAttach, true);
                _sound.PlayWarn();
                return;
            }
            bool ok = _backend.AddGeneralPurchasePoints(25);
            SetMessage(ok ? UiText.MsgGenPtsOk : (". " + UiText.MsgNeedMatch), !ok);
            if (ok) _sound.PlayEnable(); else _sound.PlayWarn();
        }

        private void RefreshSwitches()
        {
            _rowFastBuild.Invalidate();
            _rowInfAmmo.Invalidate();
            _rowRevealMap.Invalidate();
            _rowRevealStealth.Invalidate();
            _rowFastProd.Invalidate();
            _btnInfPowerRow.Invalidate();
            _btnClearTracked.Invalidate();
        }

        private void SetMessage(string text, bool isWarning)
        {
            _footerMsg = text;
            _footerIsWarn = isWarning;
            _bottomBar.Invalidate();
        }

        private void ShowHelpDialog()
        {
            using (HelpDialogForm dlg = new HelpDialogForm(_pal))
            {
                dlg.ShowDialog(this);
            }
        }
    }

    internal static class Program
    {
        private static int RunSelfTest(string exePath)
        {
            string outPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "self_test_result.txt");
            List<string> lines = new List<string>();
            try
            {
                if (!File.Exists(exePath))
                {
                    lines.Add("ERROR: File not found: " + exePath);
                    File.WriteAllLines(outPath, lines.ToArray(), Encoding.UTF8);
                    return 1;
                }

                byte[] fileBytes = File.ReadAllBytes(exePath);
                PeLayout pe = AobScanner.ParsePeHeader(fileBytes);
                bool foundText = false;
                CodeSectionInfo textSec = default(CodeSectionInfo);
                for (int i = 0; i < pe.Sections.Count; i++)
                {
                    if (pe.Sections[i].Name == ".text")
                    {
                        textSec = pe.Sections[i];
                        foundText = true;
                        break;
                    }
                }
                if (!foundText)
                {
                    lines.Add("ERROR: .text section not found");
                    File.WriteAllLines(outPath, lines.ToArray(), Encoding.UTF8);
                    return 1;
                }

                uint copyLen = Math.Min(textSec.RawSize, (uint)fileBytes.Length - textSec.RawOffset);
                byte[] textBuf = new byte[copyLen];
                Buffer.BlockCopy(fileBytes, (int)textSec.RawOffset, textBuf, 0, (int)copyLen);

                uint textVa = pe.ImageBase + textSec.VirtualAddress;
                SignatureSet sigs = SignatureDefinitions.ResolveFromBuffer(textBuf, textVa);

                lines.Add("Target: " + exePath);
                lines.Add(string.Format("ImageBase=0x{0:X8}, .text VA=0x{1:X8}, Size=0x{2:X}", pe.ImageBase, textVa, copyLen));
                lines.Add(string.Format("Resolved: {0}/15 (IsReady={1})", sigs.ResolvedCount, sigs.IsReady));
                lines.AddRange(sigs.DiagnosticLines);

                // Verify cave emitter builds cleanly with zero out-of-range branches
                if (sigs.IsReady)
                {
                    X86Emitter testAsm = new X86Emitter(0x10000000u);
                    testAsm.EmitUInt32(1u);
                    testAsm.Align(16);
                    testAsm.Mark("Helper");
                    testAsm.EmitBytes(0x83, 0x3D); testAsm.EmitUInt32(0x10000000u); testAsm.EmitByte(0x00);
                    testAsm.EmitJzShort("RetYes");
                    testAsm.EmitBytes(0x85, 0xC0); testAsm.EmitJzShort("RetNo");
                    testAsm.EmitBytes(0x8B, 0x80); testAsm.EmitUInt32(sigs.ObjTeamOffset);
                    testAsm.EmitBytes(0x85, 0xC0); testAsm.EmitJzShort("RetNo");
                    testAsm.EmitBytes(0x8B, 0x40, sigs.TeamProtoOffset);
                    testAsm.EmitBytes(0x85, 0xC0); testAsm.EmitJzShort("RetNo");
                    testAsm.EmitBytes(0x8B, 0x40, sigs.ProtoOwnerOffset);
                    testAsm.EmitBytes(0x85, 0xC0); testAsm.EmitJzShort("RetNo");
                    testAsm.EmitByte(0x52);
                    testAsm.EmitBytes(0x8B, 0x15); testAsm.EmitUInt32(sigs.PtrThePlayerList);
                    testAsm.EmitBytes(0x85, 0xD2); testAsm.EmitJzShort("PopNo");
                    testAsm.EmitBytes(0x3B, 0x42, 0x0C, 0x5A, 0xC3);
                    testAsm.Mark("RetYes"); testAsm.EmitBytes(0x31, 0xC0, 0xC3);
                    testAsm.Mark("RetNo"); testAsm.EmitBytes(0x0C, 0x01, 0xC3);
                    testAsm.Mark("PopNo"); testAsm.EmitBytes(0x5A, 0x0C, 0x01, 0xC3);
                    testAsm.Align(16);
                    testAsm.Mark("HelperIdx");
                    testAsm.EmitByte(0x52);
                    testAsm.EmitBytes(0x8B, 0x15); testAsm.EmitUInt32(sigs.PtrThePlayerList);
                    testAsm.EmitBytes(0x85, 0xD2); testAsm.EmitJzShort("IdxPopNo");
                    testAsm.EmitBytes(0x8B, 0x52, 0x0C);
                    testAsm.EmitBytes(0x85, 0xD2); testAsm.EmitJzShort("IdxPopNo");
                    testAsm.EmitBytes(0x3B, 0x42, 0x24, 0x5A, 0xC3);
                    testAsm.Mark("IdxPopNo"); testAsm.EmitBytes(0x5A, 0x0C, 0x01, 0xC3);
                    testAsm.Align(16);
                    testAsm.EmitBytes(0x8B, 0x44, 0x24, 0x0C);
                    testAsm.EmitCallLabel("HelperIdx");
                    testAsm.EmitJzShort("PartStatusClear");
                    testAsm.EmitBytes(0x57, 0x8B, 0x7C, 0x24, 0x10);
                    testAsm.EmitJmpAbs(sigs.MatchShroudPartStatus + 31);
                    testAsm.Mark("PartStatusClear");
                    testAsm.EmitBytes(0xB8, 0x01, 0x00, 0x00, 0x00, 0x5E, 0x59, 0xC2, 0x04, 0x00);
                    byte[] built = testAsm.Build();
                    lines.Add(string.Format("CaveHelperBytes={0}", built.Length));
                }

                File.WriteAllLines(outPath, lines.ToArray(), Encoding.UTF8);
                return sigs.IsReady ? 0 : 1;
            }
            catch (Exception ex)
            {
                lines.Add("EXCEPTION: " + ex);
                File.WriteAllLines(outPath, lines.ToArray(), Encoding.UTF8);
                return 1;
            }
        }

        [STAThread]
        private static int Main(string[] args)
        {
            if (args != null && args.Length >= 2 && args[0] == "--self-test")
            {
                return RunSelfTest(args[1]);
            }

            try { NativeMethods.SetProcessDPIAware(); } catch { }
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new MainForm());
            return 0;
        }
    }
}
