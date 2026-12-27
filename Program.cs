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
[assembly: AssemblyDescription("Trainer for TheSuperHackers GeneralsGameCode (weekly-2026-12-11 to 12-25)")]
[assembly: AssemblyCopyright("Copyright (C) 2026 Mr.chen (Dreamry2C) - GNU GPL v3.0")]
[assembly: AssemblyVersion("2026.12.25.0")]
[assembly: AssemblyFileVersion("2026.12.25.0")]
[assembly: AssemblyInformationalVersion("v2026-12-25")]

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

    internal enum SignatureId
    {
        ThePlayerList,
        TheInGameUI,
        TheWritableGlobalData,
        TheGameLogic,
        DozerBuild_F3,
        WeaponAmmo_F4,
        Production_ShiftF,
        Shroud_GetStatus,
        Shroud_GetStatusWorld,
        Shroud_FlatTerrain,
        Shroud_W3DRenderCopy,
        Shroud_PartObjStatus,
        Shroud_RadarDraw,
        Stealth_CalcLook,
        Stealth_RadarRender,
        Obj_GetControllingPlayer,
        Count
    }

    internal enum SignatureResult { Pending, Missing, Ambiguous, InvalidLayout, Resolved }

    internal sealed class SignatureSet
    {
        public uint PtrThePlayerList;
        public uint PtrTheInGameUI;
        public uint PtrTheWritableGlobalData;
        public uint PtrTheGameLogic;
        public uint GameModeOffset;

        public uint MatchDozerBuild;
        public uint MatchWeaponAmmo;
        public uint MatchProduction;
        public uint MatchShroudGetStatus;
        public uint MatchShroudGetStatusWorld;
        public uint MatchShroudFlatTerrain;
        public uint MatchShroudW3DRenderCopy;
        public uint MatchShroudW3DRelease;
        public int ShroudW3DVariant; // 1 = 12-11 (dl), 2 = 12-04 / 12-18..12-25 (cl)
        public uint MatchShroudPartStatus;
        public uint MatchShroudRadarDraw;
        public uint MatchStealthCalcLook;
        public uint MatchStealthRadarRender;
        public uint MatchObjGetControllingPlayer;

        public uint ObjTeamOffset;
        public byte TeamProtoOffset;
        public byte ProtoOwnerOffset;

        public int ResolvedCount { get; private set; }
        public readonly SignatureResult[] Results = new SignatureResult[(int)SignatureId.Count];
        public List<string> DiagnosticLines = new List<string>();

        public bool IsResolved(SignatureId id)
        {
            return Results[(int)id] == SignatureResult.Resolved;
        }

        public void MarkResolved(SignatureId id)
        {
            Results[(int)id] = SignatureResult.Resolved;
            ResolvedCount++;
        }

        public bool HasAnyResolved
        {
            get { return ResolvedCount > 0; }
        }

        public bool IsReady
        {
            get { return ResolvedCount == (int)SignatureId.Count; }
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
        public const string PatTheGameLogic = "A1 ?? ?? ?? ?? 53 56 57 8B 80 ?? ?? 00 00 83 F8 06 74 09 83 F8 04 0F 85";
        public const string PatDozerBuild = "D9 05 ?? ?? ?? ?? D8 74 24 14 D9 86 9C 01 00 00 D8 C1 D9 9E 9C 01 00 00 8B 03 DD D8 89 44 24 10 FF 50 10 D8 74 24 14";
        public const string PatWeaponAmmo = "8B 4E 30 8B 46 14 49 48 89 4E 30 89 46 14 0F 85";
        public const string PatProduction = "DB 47 14 89 44 24 10 DB 44 24 10 DE F9 D8 0D ?? ?? ?? ?? D9 57 10 D8 1D ?? ?? ?? ?? DF E0 F6 C4 01 0F 85";
        public const string PatShroudGetStatus = "57 8B 7C 24 08 85 FF 7D 09 B8 02 00 00 00 5F C2 0C 00";
        public const string PatShroudGetStatusWorld = "55 8B EC 83 EC 08 8B 45 0C 8B D1 53 56 D9 00 D8 62 10";
        public const string PatShroudFlatTerrain = "8B 87 8C 05 00 00 85 C0 75 25 8B 8F 38 05 00 00 85 C9 74 1B";
        public const string PatShroudW3DRenderCopy = "8B D8 8A 46 35 84 C0 89 5D EC 74 10 8A 56 36 53 52 8B CE C6 46 35 00 E8 ?? ?? ?? ?? 8B 46 20";
        public const string PatShroudW3DRenderCopyV2 = "8A 4E 35 89 45 FC 84 C9 74 10 8A 4E 36 50 51 8B CE C6 46 35 00 E8 ?? ?? ?? ?? 8B 46 20";
        public const string PatShroudPartStatus = "8A 48 44 84 C9 75 13 8B 4C 24 0C 33 C0 C7 44 8E 30 00 00 00 00 5E 59 C2 04 00 57 8B 7C 24 10 8B 44 BE 30";
        public const string PatShroudRadarDraw = "8B 0D ?? ?? ?? ?? 8A 81 71 0A 00 00 84 C0 74 2D 8B 44 24 1C 6A 02 6A FF";
        public const string PatStealthCalcLook = "A9 00 00 02 00 89 4C 24 10 74 14 33 C0 83 FE 02 0F 94 C0 5F 5E 83 C0 03 5D 83 C4 08 C2 08 00 8B C6 5F 83 E8 02 5E F7 D8 1B C0 5D 83 E0 04 40";
        public const string PatStealthRadarRender = "8B 86 E0 01 00 00 8B 0D ?? ?? ?? ?? 50 E8 ?? ?? ?? ?? 85 C0 75 24 8B 86 ?? 00 00 00 A9 00 00 01 00 74 17 A9 00 00 02 00 75 10";
        public const string PatObjGetControllingPlayer = "8B 89 ?? ?? 00 00 85 C9 74 05 E9 ?? ?? ?? ?? 33 C0 C3";

        public static SignatureSet ResolveFromBuffer(byte[] codeBuf, uint codeBaseVa)
        {
            SignatureSet set = new SignatureSet();

            uint hitPlayerList = FindUnique(codeBuf, codeBaseVa, SignatureId.ThePlayerList, PatThePlayerList, set);
            if (hitPlayerList != 0)
            {
                int off = (int)(hitPlayerList - codeBaseVa) + 6;
                if (off + 4 <= codeBuf.Length)
                {
                    set.PtrThePlayerList = BitConverter.ToUInt32(codeBuf, off);
                    set.MarkResolved(SignatureId.ThePlayerList);
                    set.DiagnosticLines.Add(string.Format("  -> PtrThePlayerList = 0x{0:X8}", set.PtrThePlayerList));
                }
            }

            uint hitInGameUI = FindUnique(codeBuf, codeBaseVa, SignatureId.TheInGameUI, PatTheInGameUI, set);
            if (hitInGameUI != 0)
            {
                int off = (int)(hitInGameUI - codeBaseVa) + 2;
                if (off + 4 <= codeBuf.Length)
                {
                    set.PtrTheInGameUI = BitConverter.ToUInt32(codeBuf, off);
                    set.MarkResolved(SignatureId.TheInGameUI);
                    set.DiagnosticLines.Add(string.Format("  -> PtrTheInGameUI = 0x{0:X8}", set.PtrTheInGameUI));
                }
            }

            uint hitGlobalData = FindUnique(codeBuf, codeBaseVa, SignatureId.TheWritableGlobalData, PatTheWritableGlobalData, set);
            if (hitGlobalData != 0)
            {
                int off = (int)(hitGlobalData - codeBaseVa) + 2;
                if (off + 4 <= codeBuf.Length)
                {
                    set.PtrTheWritableGlobalData = BitConverter.ToUInt32(codeBuf, off);
                    set.MarkResolved(SignatureId.TheWritableGlobalData);
                    set.DiagnosticLines.Add(string.Format("  -> PtrTheWritableGlobalData = 0x{0:X8}", set.PtrTheWritableGlobalData));
                }
            }

            uint hitGameLogic = FindUnique(codeBuf, codeBaseVa, SignatureId.TheGameLogic, PatTheGameLogic, set);
            if (hitGameLogic != 0)
            {
                int off = (int)(hitGameLogic - codeBaseVa);
                if (off + 14 <= codeBuf.Length)
                {
                    uint ptrGameLogic = BitConverter.ToUInt32(codeBuf, off + 1);
                    uint gameModeOff = BitConverter.ToUInt32(codeBuf, off + 10);
                    if (ptrGameLogic != 0 && gameModeOff < 0x1000)
                    {
                        set.PtrTheGameLogic = ptrGameLogic;
                        set.GameModeOffset = gameModeOff;
                        set.MarkResolved(SignatureId.TheGameLogic);
                        set.DiagnosticLines.Add(string.Format("  -> PtrTheGameLogic = 0x{0:X8}, m_gameMode=0x{1:X}", ptrGameLogic, gameModeOff));
                    }
                }
            }

            set.MatchDozerBuild = FindUnique(codeBuf, codeBaseVa, SignatureId.DozerBuild_F3, PatDozerBuild, set);
            if (set.MatchDozerBuild != 0) set.MarkResolved(SignatureId.DozerBuild_F3);

            set.MatchWeaponAmmo = FindUnique(codeBuf, codeBaseVa, SignatureId.WeaponAmmo_F4, PatWeaponAmmo, set);
            if (set.MatchWeaponAmmo != 0) set.MarkResolved(SignatureId.WeaponAmmo_F4);

            set.MatchProduction = FindUnique(codeBuf, codeBaseVa, SignatureId.Production_ShiftF, PatProduction, set);
            if (set.MatchProduction != 0) set.MarkResolved(SignatureId.Production_ShiftF);

            set.MatchShroudGetStatus = FindUnique(codeBuf, codeBaseVa, SignatureId.Shroud_GetStatus, PatShroudGetStatus, set);
            if (set.MatchShroudGetStatus != 0) set.MarkResolved(SignatureId.Shroud_GetStatus);

            set.MatchShroudGetStatusWorld = FindUnique(codeBuf, codeBaseVa, SignatureId.Shroud_GetStatusWorld, PatShroudGetStatusWorld, set);
            if (set.MatchShroudGetStatusWorld != 0) set.MarkResolved(SignatureId.Shroud_GetStatusWorld);

            set.MatchShroudFlatTerrain = FindUnique(codeBuf, codeBaseVa, SignatureId.Shroud_FlatTerrain, PatShroudFlatTerrain, set);
            if (set.MatchShroudFlatTerrain != 0) set.MarkResolved(SignatureId.Shroud_FlatTerrain);

            List<uint> w3dHits1 = AobScanner.ScanBuffer(codeBuf, codeBaseVa, AobScanner.ParsePattern(PatShroudW3DRenderCopy), 2);
            List<uint> w3dHits2 = AobScanner.ScanBuffer(codeBuf, codeBaseVa, AobScanner.ParsePattern(PatShroudW3DRenderCopyV2), 2);
            if (w3dHits1.Count == 1 && w3dHits2.Count == 0)
            {
                set.MatchShroudW3DRenderCopy = w3dHits1[0];
                set.ShroudW3DVariant = 1;
                set.Results[(int)SignatureId.Shroud_W3DRenderCopy] = SignatureResult.InvalidLayout;
                set.DiagnosticLines.Add(string.Format("[OK] {0} (v1): 0x{1:X8}", SignatureId.Shroud_W3DRenderCopy, set.MatchShroudW3DRenderCopy));
                int startOff = (int)(set.MatchShroudW3DRenderCopy - codeBaseVa);
                int maxScan = Math.Min(startOff + 0x100, codeBuf.Length - 6);
                for (int i = startOff + 32; i <= maxScan; i++)
                {
                    if (codeBuf[i] == 0x8B && codeBuf[i + 1] == 0x5D && codeBuf[i + 2] == 0xEC &&
                        codeBuf[i + 3] == 0x8B && codeBuf[i + 4] == 0xCB && codeBuf[i + 5] == 0xE8)
                    {
                        set.MatchShroudW3DRelease = codeBaseVa + (uint)i;
                        set.MarkResolved(SignatureId.Shroud_W3DRenderCopy);
                        set.DiagnosticLines.Add(string.Format("  -> ShroudRelease = 0x{0:X8}", set.MatchShroudW3DRelease));
                        break;
                    }
                }
            }
            else if (w3dHits2.Count == 1 && w3dHits1.Count == 0)
            {
                set.MatchShroudW3DRenderCopy = w3dHits2[0];
                set.ShroudW3DVariant = 2;
                set.Results[(int)SignatureId.Shroud_W3DRenderCopy] = SignatureResult.InvalidLayout;
                set.DiagnosticLines.Add(string.Format("[OK] {0} (v2): 0x{1:X8}", SignatureId.Shroud_W3DRenderCopy, set.MatchShroudW3DRenderCopy));
                int startOff = (int)(set.MatchShroudW3DRenderCopy - codeBaseVa);
                int maxScan = Math.Min(startOff + 0x120, codeBuf.Length - 7);
                for (int i = startOff + 30; i <= maxScan; i++)
                {
                    if (codeBuf[i] == 0x8B && codeBuf[i + 1] == 0x75 && codeBuf[i + 2] == 0xFC &&
                        codeBuf[i + 3] == 0x5F && codeBuf[i + 4] == 0x5B && codeBuf[i + 5] == 0x85 && codeBuf[i + 6] == 0xF6)
                    {
                        set.MatchShroudW3DRelease = codeBaseVa + (uint)i;
                        set.MarkResolved(SignatureId.Shroud_W3DRenderCopy);
                        set.DiagnosticLines.Add(string.Format("  -> ShroudRelease = 0x{0:X8}", set.MatchShroudW3DRelease));
                        break;
                    }
                }
            }
            else
            {
                int totalW3dHits = w3dHits1.Count + w3dHits2.Count;
                set.Results[(int)SignatureId.Shroud_W3DRenderCopy] = totalW3dHits == 0 ? SignatureResult.Missing : SignatureResult.Ambiguous;
                set.DiagnosticLines.Add(string.Format("[FAIL] {0}: v1={1}, v2={2}", SignatureId.Shroud_W3DRenderCopy, w3dHits1.Count, w3dHits2.Count));
            }

            set.MatchShroudPartStatus = FindUnique(codeBuf, codeBaseVa, SignatureId.Shroud_PartObjStatus, PatShroudPartStatus, set);
            if (set.MatchShroudPartStatus != 0) set.MarkResolved(SignatureId.Shroud_PartObjStatus);

            set.MatchShroudRadarDraw = FindUnique(codeBuf, codeBaseVa, SignatureId.Shroud_RadarDraw, PatShroudRadarDraw, set);
            if (set.MatchShroudRadarDraw != 0) set.MarkResolved(SignatureId.Shroud_RadarDraw);

            set.MatchStealthCalcLook = FindUnique(codeBuf, codeBaseVa, SignatureId.Stealth_CalcLook, PatStealthCalcLook, set);
            if (set.MatchStealthCalcLook != 0) set.MarkResolved(SignatureId.Stealth_CalcLook);

            set.MatchStealthRadarRender = FindUnique(codeBuf, codeBaseVa, SignatureId.Stealth_RadarRender, PatStealthRadarRender, set);
            if (set.MatchStealthRadarRender != 0) set.MarkResolved(SignatureId.Stealth_RadarRender);

            uint hitCtrl = FindUnique(codeBuf, codeBaseVa, SignatureId.Obj_GetControllingPlayer, PatObjGetControllingPlayer, set);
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
                        set.MarkResolved(SignatureId.Obj_GetControllingPlayer);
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

        private static uint FindUnique(byte[] buf, uint baseVa, SignatureId label, string pattern, SignatureSet set)
        {
            PatternToken[] toks = AobScanner.ParsePattern(pattern);
            List<uint> hits = AobScanner.ScanBuffer(buf, baseVa, toks, 2);
            // A unique hit may still fail a required layout or pointer check.
            set.Results[(int)label] = hits.Count == 0 ? SignatureResult.Missing :
                hits.Count > 1 ? SignatureResult.Ambiguous : SignatureResult.InvalidLayout;
            if (hits.Count == 1)
            {
                set.DiagnosticLines.Add(string.Format("[OK] {0}: 0x{1:X8}", label, hits[0]));
                return hits[0];
            }
            set.DiagnosticLines.Add(string.Format("[FAIL] {0}: hits={1}", label, hits.Count));
            return 0;
        }
    }

    internal sealed class GameTrainerBackend : IDisposable
    {
        public int AttachedPid { get; private set; }
        public IntPtr ProcessHandle { get; private set; }
        public SignatureSet Signatures { get; private set; }
        // Keep an unsuccessful scan available to the diagnostics view without
        // publishing a partial result to the game controls.
        public SignatureSet LastScan { get; private set; }
        public bool CanUseUnits
        {
            get { return IsAttached && Signatures.IsResolved(SignatureId.TheInGameUI); }
        }
        public bool CanUseResources
        {
            get { return IsAttached && Signatures.IsResolved(SignatureId.ThePlayerList); }
        }
        public bool CanFastBuild
        {
            get { return IsAttached && _fastBuildPatches.Count > 0; }
        }
        public bool CanAmmoPatch
        {
            get { return IsAttached && _ammoPatches.Count > 0; }
        }
        public bool CanProductionPatch
        {
            get { return IsAttached && _productionPatches.Count > 0; }
        }
        public bool CanRevealMap
        {
            get { return IsAttached && _revealPatches.Count > 0; }
        }
        public bool CanRevealStealth
        {
            get { return IsAttached && _revealStealthPatches.Count > 0; }
        }
        public bool CanUseScope
        {
            get { return CanFastBuild || CanAmmoPatch || CanProductionPatch; }
        }
        public bool HasAnyGlobalSwitch
        {
            get { return CanUseScope || CanRevealMap || CanRevealStealth; }
        }
        public bool HasAnyFeature
        {
            get { return CanUseUnits || CanUseResources || HasAnyGlobalSwitch; }
        }
        public bool GlobalSwitchesReady
        {
            get
            {
                return IsAttached && _fastBuildPatches.Count > 0 && _ammoPatches.Count > 0 &&
                    _productionPatches.Count > 0 && _revealPatches.Count > 0 && _revealStealthPatches.Count > 0;
            }
        }
        public bool AllFeaturesReady
        {
            get { return CanUseUnits && CanUseResources && GlobalSwitchesReady; }
        }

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
            get { return ProcessHandle != IntPtr.Zero && Signatures != null && Signatures.HasAnyResolved; }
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
                        if (!p.HasExited && Signatures != null && Signatures.HasAnyResolved)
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

            LastScan = null;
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
                    LastScan = sigs;
                    if (!sigs.HasAnyResolved)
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
                    // If initialization threw after assigning the connection,
                    // the handle closed below must not look attached on the next tick.
                    if (ProcessHandle == hProc)
                    {
                        AttachedPid = 0;
                        ProcessHandle = IntPtr.Zero;
                        Signatures = null;
                    }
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

            bool hasPlayerList = Signatures.IsResolved(SignatureId.ThePlayerList);
            bool hasObjectScope = hasPlayerList && Signatures.IsResolved(SignatureId.Obj_GetControllingPlayer);

            uint dozer1Addr = 0, dozer2Addr = 0, ammoAddr = 0, prodAddr = 0;
            byte[] origDozer1 = null, origDozer2 = null, origAmmo = null, origProd = null;
            bool fastBuildReady = false;
            if (hasObjectScope && Signatures.IsResolved(SignatureId.DozerBuild_F3))
            {
                dozer1Addr = Signatures.MatchDozerBuild;
                dozer2Addr = Signatures.MatchDozerBuild + 35;
                origDozer1 = ReadBytesRaw(ProcessHandle, dozer1Addr, 10);
                origDozer2 = ReadBytesRaw(ProcessHandle, dozer2Addr, 8);
                fastBuildReady =
                    origDozer1 != null && origDozer1[0] == 0xD9 && origDozer1[6] == 0xD8 &&
                    origDozer2 != null && origDozer2[0] == 0xD8 && origDozer2[4] == 0x8B;
            }

            bool ammoReady = false;
            if (hasObjectScope && Signatures.IsResolved(SignatureId.WeaponAmmo_F4))
            {
                ammoAddr = Signatures.MatchWeaponAmmo;
                origAmmo = ReadBytesRaw(ProcessHandle, ammoAddr, 8);
                ammoReady = origAmmo != null && origAmmo[6] == 0x49 && origAmmo[7] == 0x48;
            }

            bool prodReady = false;
            if (hasObjectScope && Signatures.IsResolved(SignatureId.Production_ShiftF))
            {
                prodAddr = Signatures.MatchProduction + 33;
                origProd = ReadBytesRaw(ProcessHandle, prodAddr, 6);
                prodReady = origProd != null && origProd[0] == 0x0F && origProd[1] == 0x85;
            }

            bool isW3dV2 = Signatures.ShroudW3DVariant == 2;
            uint flatShroudAddr = 0, w3dFill1Addr = 0, w3dFill1bAddr = 0, w3dFill2Addr = 0;
            uint statusCellAddr = 0, statusWorldAddr = 0, partStatusAddr = 0, radarDrawAddr = 0;
            byte[] origFlat = null, origW3d1 = null, origW3d1b = null, origW3d2 = null;
            byte[] origStatusCell = null, origStatusWorld = null, origPartStatus = null, origRadarDraw = null;
            bool revealReady = false;
            if (hasPlayerList &&
                Signatures.IsResolved(SignatureId.Shroud_GetStatus) &&
                Signatures.IsResolved(SignatureId.Shroud_GetStatusWorld) &&
                Signatures.IsResolved(SignatureId.Shroud_FlatTerrain) &&
                Signatures.IsResolved(SignatureId.Shroud_W3DRenderCopy) &&
                Signatures.IsResolved(SignatureId.Shroud_PartObjStatus) &&
                Signatures.IsResolved(SignatureId.Shroud_RadarDraw))
            {
                flatShroudAddr = Signatures.MatchShroudFlatTerrain + 18;
                w3dFill1Addr = Signatures.MatchShroudW3DRenderCopy + (uint)(isW3dV2 ? 8 : 10);
                w3dFill1bAddr = Signatures.MatchShroudW3DRenderCopy + (uint)(isW3dV2 ? 17 : 19);
                w3dFill2Addr = Signatures.MatchShroudW3DRenderCopy + (uint)(isW3dV2 ? 26 : 28);
                statusCellAddr = Signatures.MatchShroudGetStatus;
                statusWorldAddr = Signatures.MatchShroudGetStatusWorld;
                partStatusAddr = Signatures.MatchShroudPartStatus + 26;
                radarDrawAddr = Signatures.MatchShroudRadarDraw + 14;

                origFlat = ReadBytesRaw(ProcessHandle, flatShroudAddr, 1);
                origW3d1 = ReadBytesRaw(ProcessHandle, w3dFill1Addr, 5);
                origW3d1b = ReadBytesRaw(ProcessHandle, w3dFill1bAddr, 4);
                origW3d2 = ReadBytesRaw(ProcessHandle, w3dFill2Addr, 5);
                origStatusCell = ReadBytesRaw(ProcessHandle, statusCellAddr, 5);
                origStatusWorld = ReadBytesRaw(ProcessHandle, statusWorldAddr, 6);
                origPartStatus = ReadBytesRaw(ProcessHandle, partStatusAddr, 5);
                origRadarDraw = ReadBytesRaw(ProcessHandle, radarDrawAddr, 1);

                revealReady =
                    origFlat != null && origFlat[0] == 0x74 &&
                    origW3d1 != null && origW3d1[0] == 0x74 && origW3d1[1] == 0x10 &&
                    origW3d1b != null && origW3d1b[0] == 0xC6 && origW3d1b[1] == 0x46 && origW3d1b[2] == 0x35 && origW3d1b[3] == 0x00 &&
                    origW3d2 != null && origW3d2[0] == 0x8B && origW3d2[1] == 0x46 &&
                    origStatusCell != null && origStatusCell[0] == 0x57 &&
                    origStatusWorld != null && origStatusWorld[0] == 0x55 &&
                    origPartStatus != null && origPartStatus[0] == 0x57 && origPartStatus[1] == 0x8B && origPartStatus[2] == 0x7C && origPartStatus[3] == 0x24 && origPartStatus[4] == 0x10 &&
                    origRadarDraw != null && origRadarDraw[0] == 0x74 &&
                    Signatures.MatchShroudW3DRelease > w3dFill2Addr;
            }

            if (Signatures.IsResolved(SignatureId.Stealth_CalcLook) &&
                Signatures.IsResolved(SignatureId.Stealth_RadarRender))
            {
                uint stealthCalcAddr = Signatures.MatchStealthCalcLook + 45;
                uint stealthRadarAddr = Signatures.MatchStealthRadarRender + 20;
                byte[] origStealthCalc = ReadBytesRaw(ProcessHandle, stealthCalcAddr, 1);
                byte[] origStealthRadar = ReadBytesRaw(ProcessHandle, stealthRadarAddr, 1);
                if (origStealthCalc != null && origStealthCalc[0] == 0x04 &&
                    origStealthRadar != null && origStealthRadar[0] == 0x75)
                {
                    // Stealth reveal on 3D map (return STEALTHLOOK_VISIBLE_FRIENDLY=1 instead of INVISIBLE=5) & minimap radar
                    _revealStealthPatches.Add(new CodePatch("Stealth_CalcLook", stealthCalcAddr, new byte[] { 0x00 }, origStealthCalc));
                    _revealStealthPatches.Add(new CodePatch("Stealth_RadarRender", stealthRadarAddr, new byte[] { 0xEB }, origStealthRadar));
                }
            }

            bool needObjectHelper = fastBuildReady || ammoReady || prodReady;
            if (!needObjectHelper && !revealReady)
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

            if (needObjectHelper)
            {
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
            }

            if (revealReady)
            {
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
            }

            uint stubDozer1Va = 0, stubDozer2Va = 0, stubAmmoVa = 0, stubProdVa = 0;
            if (fastBuildReady)
            {
                // Stub 1: DozerBuild_1 (+0, 10 bytes) -> return to +10
                asm.Align(16);
                stubDozer1Va = asm.CurrentVa;
                for (int i = 0; i < 6; i++) asm.EmitByte(origDozer1[i]); // fld [const100]
                asm.EmitBytes(0x8B, 0xC6); // mov eax, esi (building Object*)
                asm.EmitCallLabel("Helper");
                asm.EmitJzShort("Dozer1SkipFdiv");
                for (int i = 6; i < 10; i++) asm.EmitByte(origDozer1[i]); // fdiv [esp+14h]
                asm.Mark("Dozer1SkipFdiv");
                asm.EmitJmpAbs(dozer1Addr + 10);

                // Stub 2: DozerBuild_2 (+35, 8 bytes) -> return to +43
                asm.Align(16);
                stubDozer2Va = asm.CurrentVa;
                asm.EmitBytes(0x8B, 0xC6); // mov eax, esi
                asm.EmitCallLabel("Helper");
                asm.EmitJzShort("Dozer2SkipFdiv");
                for (int i = 0; i < 4; i++) asm.EmitByte(origDozer2[i]); // fdiv [esp+14h]
                asm.Mark("Dozer2SkipFdiv");
                for (int i = 4; i < 8; i++) asm.EmitByte(origDozer2[i]); // mov eax, [esp+10h]
                asm.EmitJmpAbs(dozer2Addr + 8);
            }

            if (ammoReady)
            {
                // Stub 3: WeaponAmmo (+0, 8 bytes) -> return to +8
                asm.Align(16);
                stubAmmoVa = asm.CurrentVa;
                asm.EmitBytes(0x8B, 0xC7); // mov eax, edi (sourceObj, may be null)
                asm.EmitCallLabel("Helper");
                asm.EmitJzShort("AmmoSkipDec");
                for (int i = 0; i < 8; i++) asm.EmitByte(origAmmo[i]); // mov ecx,[esi+30]; mov eax,[esi+14]; dec ecx; dec eax
                asm.EmitJmpAbs(ammoAddr + 8);
                asm.Mark("AmmoSkipDec");
                for (int i = 0; i < 7; i++) asm.EmitByte(origAmmo[i]); // mov ecx,[esi+30]; mov eax,[esi+14]; dec ecx
                asm.EmitBytes(0x85, 0xC0); // test eax, eax (set ZF for jne empty-clip check)
                asm.EmitJmpAbs(ammoAddr + 8);
            }

            if (prodReady)
            {
                // Stub 4: Production (+33, 6 bytes: jne origTarget)
                asm.Align(16);
                stubProdVa = asm.CurrentVa;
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
            }

            uint stubShroudCellVa = 0, stubShroudWorldVa = 0, stubPartStatusVa = 0;
            if (revealReady)
            {
                // Stub 5: Shroud_GetStatus (cell x, y) -> returns 0 (CLEAR) for localPlayer only
                asm.Align(16);
                stubShroudCellVa = asm.CurrentVa;
                asm.EmitBytes(0x8B, 0x44, 0x24, 0x04); // mov eax, [esp + 4] (playerIndex)
                asm.EmitCallLabel("HelperIdx");
                asm.EmitJzShort("CellClear");
                asm.EmitBytes(origStatusCell);
                asm.EmitJmpAbs(statusCellAddr + 5);
                asm.Mark("CellClear");
                asm.EmitBytes(0x31, 0xC0, 0xC2, 0x0C, 0x00); // xor eax, eax; ret 0x0C

                // Stub 6: Shroud_GetStatusWorld (Coord3D*) -> returns 0 (CLEAR) for localPlayer only
                asm.Align(16);
                stubShroudWorldVa = asm.CurrentVa;
                asm.EmitBytes(0x8B, 0x44, 0x24, 0x04); // mov eax, [esp + 4] (playerIndex)
                asm.EmitCallLabel("HelperIdx");
                asm.EmitJzShort("WorldClear");
                asm.EmitBytes(origStatusWorld);
                asm.EmitJmpAbs(statusWorldAddr + 6);
                asm.Mark("WorldClear");
                asm.EmitBytes(0x31, 0xC0, 0xC2, 0x08, 0x00); // xor eax, eax; ret 0x08

                // Stub 7: Shroud_PartObjStatus (PartitionData::getShroudStatus) -> returns 1 (OBJECTSHROUD_CLEAR) for localPlayer only
                asm.Align(16);
                stubPartStatusVa = asm.CurrentVa;
                asm.EmitBytes(0x8B, 0x44, 0x24, 0x0C); // mov eax, [esp + 0x0C] (playerIndex)
                asm.EmitCallLabel("HelperIdx");
                asm.EmitJzShort("PartStatusClear");
                asm.EmitBytes(origPartStatus);
                asm.EmitJmpAbs(partStatusAddr + 5);
                asm.Mark("PartStatusClear");
                asm.EmitBytes(0xB8, 0x01, 0x00, 0x00, 0x00, 0x5E, 0x59, 0xC2, 0x04, 0x00); // mov eax, 1; pop esi; pop ecx; ret 4
            }

            byte[] caveBytes = asm.Build();
            if (!WriteCodeBytes(_caveBase, caveBytes))
            {
                NativeMethods.VirtualFreeEx(ProcessHandle, new IntPtr(unchecked((int)_caveBase)), UIntPtr.Zero, NativeMethods.MEM_RELEASE);
                _caveBase = 0;
                return;
            }

            if (fastBuildReady)
            {
                _fastBuildPatches.Add(new CodePatch("DozerBuild_1", dozer1Addr, BuildJmpPatch(dozer1Addr, stubDozer1Va, 10), origDozer1));
                _fastBuildPatches.Add(new CodePatch("DozerBuild_2", dozer2Addr, BuildJmpPatch(dozer2Addr, stubDozer2Va, 8), origDozer2));
            }
            if (ammoReady)
            {
                _ammoPatches.Add(new CodePatch("WeaponAmmo_Dec", ammoAddr, BuildJmpPatch(ammoAddr, stubAmmoVa, 8), origAmmo));
            }
            if (prodReady)
            {
                _productionPatches.Add(new CodePatch("Production_Jne", prodAddr, BuildJmpPatch(prodAddr, stubProdVa, 6), origProd));
            }
            if (revealReady)
            {
                byte[] fill1ClearPatch = Signatures.ShroudW3DVariant == 2
                    ? new byte[] { 0x90, 0x90, 0xB1, 0xFF, 0x90 }
                    : new byte[] { 0x90, 0x90, 0xB2, 0xFF, 0x90 };
                _revealPatches.Add(new CodePatch("Shroud_FlatTerrain", flatShroudAddr, new byte[] { 0xEB }, origFlat));
                _revealPatches.Add(new CodePatch("Shroud_W3DFillClear_1", w3dFill1Addr, fill1ClearPatch, origW3d1));
                _revealPatches.Add(new CodePatch("Shroud_W3DFillClear_1b", w3dFill1bAddr, new byte[] { 0x90, 0x90, 0x90, 0x90 }, origW3d1b));
                _revealPatches.Add(new CodePatch("Shroud_W3DFillClear_2", w3dFill2Addr, BuildJmpPatch(w3dFill2Addr, Signatures.MatchShroudW3DRelease, 5), origW3d2));
                _revealPatches.Add(new CodePatch("Shroud_RadarDraw", radarDrawAddr, new byte[] { 0xEB }, origRadarDraw));
                _revealPatches.Add(new CodePatch("Shroud_GetStatus", statusCellAddr, BuildJmpPatch(statusCellAddr, stubShroudCellVa, 5), origStatusCell));
                _revealPatches.Add(new CodePatch("Shroud_GetStatusWorld", statusWorldAddr, BuildJmpPatch(statusWorldAddr, stubShroudWorldVa, 6), origStatusWorld));
                _revealPatches.Add(new CodePatch("Shroud_PartObjStatus", partStatusAddr, BuildJmpPatch(partStatusAddr, stubPartStatusVa, 5), origPartStatus));
            }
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
            LastScan = null;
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

        public bool IsInInteractiveMatch()
        {
            if (!IsAttached) return false;
            if (!Signatures.IsResolved(SignatureId.TheGameLogic)) return true;
            uint gameLogic;
            if (!TryReadUInt32(Signatures.PtrTheGameLogic, out gameLogic) || !IsValidUserPtr(gameLogic))
            {
                return false;
            }
            int mode;
            if (!TryReadInt32(gameLogic + Signatures.GameModeOffset, out mode))
            {
                return false;
            }
            // GameMode: 0=SINGLE_PLAYER, 1=LAN, 2=SKIRMISH, 3=REPLAY, 4=SHELL, 5=INTERNET, 6=NONE
            return mode >= 0 && mode < 6 && mode != 4;
        }

        public bool TryGetLocalPlayer(out uint localPlayer)
        {
            localPlayer = 0;
            if (!CanUseResources || !IsInInteractiveMatch()) return false;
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
            if (!CanUseUnits || !IsInInteractiveMatch()) return result;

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
            if (!IsAttached || !IsInInteractiveMatch()) return;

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
            public int StartMs;
            public double FreqHz;
            public int DurationMs;
            public double Amplitude;

            public ToneSegment(int startMs, double freqHz, int durationMs, double amplitude)
            {
                StartMs = startMs;
                FreqHz = freqHz;
                DurationMs = durationMs;
                Amplitude = amplitude;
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

                // Let the notes ring together, descending to the original chime's F3.
                InitPlayer(
                    new ToneSegment[]
                    {
                        new ToneSegment(0, 523.25, 300, 0.095),
                        new ToneSegment(92, 261.63, 420, 0.185),
                        new ToneSegment(188, 174.61, 560, 0.285)
                    },
                    out _disableStream,
                    out _disablePlayer);

                // Two muted taps distinguish a warning even at low volume.
                InitPlayer(
                    new ToneSegment[]
                    {
                        new ToneSegment(0, 349.23, 145, 0.225),
                        new ToneSegment(0, 174.61, 165, 0.115),
                        new ToneSegment(148, 349.23, 205, 0.200),
                        new ToneSegment(148, 174.61, 230, 0.105)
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
                totalSamples = Math.Max(totalSamples,
                    sampleRate * (segments[i].StartMs + segments[i].DurationMs) / 1000);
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

                double[] mix = new double[totalSamples];
                foreach (ToneSegment seg in segments)
                {
                    int start = sampleRate * seg.StartMs / 1000;
                    int count = (sampleRate * seg.DurationMs) / 1000;
                    int attack = Math.Min(sampleRate / 40, count / 10);
                    int release = count / 5;
                    for (int n = 0; n < count; n++)
                    {
                        double phase = 2.0 * Math.PI * seg.FreqHz * n / sampleRate;
                        double env = Math.Exp(-3.8 * Math.Max(0, n - attack) / count);
                        if (n < attack)
                            env *= 0.5 - 0.5 * Math.Cos(Math.PI * n / attack);
                        if (n >= count - release)
                            env *= 0.5 - 0.5 * Math.Cos(Math.PI * (count - 1 - n) / release);

                        double tone = Math.Sin(phase) + 0.045 * env * Math.Sin(2.0 * phase);
                        mix[start + n] += tone * env * seg.Amplitude;
                    }
                }
                foreach (double sample in mix)
                    bw.Write((short)(32767.0 * Math.Max(-1.0, Math.Min(1.0, sample))));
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
            p.WinBg = Color.FromArgb(17, 19, 22);
            p.WinBorder = Color.FromArgb(67, 71, 76);
            p.Titlebar = Color.FromArgb(25, 28, 32);
            p.Surface = Color.FromArgb(27, 30, 34);
            p.Surface2 = Color.FromArgb(36, 40, 45);
            p.SurfaceHover = Color.FromArgb(45, 50, 56);
            p.Border = Color.FromArgb(51, 54, 59);
            p.BorderStrong = Color.FromArgb(66, 71, 77);
            p.Text = Color.FromArgb(241, 242, 244);
            p.TextMuted = Color.FromArgb(169, 175, 184);
            p.TextDim = Color.FromArgb(152, 159, 169);
            p.KeyBg = Color.FromArgb(24, 27, 31);
            p.KeyBorder = Color.FromArgb(67, 71, 78);

            p.AccentBlue = Color.FromArgb(119, 185, 255);
            p.AccentAmber = Color.FromArgb(255, 188, 84);
            p.AccentEmerald = Color.FromArgb(96, 209, 160);

            p.BlueBg = Color.FromArgb(38, 52, 67);
            p.BlueBgHover = Color.FromArgb(43, 66, 89);
            p.BlueBorder = Color.FromArgb(65, 95, 125);
            p.BlueText = Color.FromArgb(124, 190, 255);

            p.RedBg = Color.FromArgb(56, 40, 43);
            p.RedBgHover = Color.FromArgb(72, 48, 53);
            p.RedBorder = Color.FromArgb(113, 68, 72);
            p.RedText = Color.FromArgb(255, 136, 129);

            p.GoldText = Color.FromArgb(255, 189, 84);

            p.GreenBg = Color.FromArgb(23, 53, 44);
            p.GreenBorder = Color.FromArgb(52, 100, 81);
            p.GreenText = Color.FromArgb(100, 214, 165);

            p.AmberBg = Color.FromArgb(57, 46, 31);
            p.AmberBorder = Color.FromArgb(119, 87, 47);
            p.AmberText = Color.FromArgb(255, 191, 90);

            p.SwitchOff = Color.FromArgb(72, 79, 88);
            p.SwitchOn = Color.FromArgb(255, 185, 71);
            p.SwitchKnob = Color.FromArgb(255, 255, 255);

            p.SegBg = Color.FromArgb(17, 19, 22);
            return p;
        }

        public static ThemePalette CreateLight()
        {
            ThemePalette p = new ThemePalette();
            p.IsDark = false;
            p.WinBg = Color.FromArgb(236, 238, 240);
            p.WinBorder = Color.FromArgb(194, 198, 205);
            p.Titlebar = Color.FromArgb(249, 250, 251);
            p.Surface = Color.FromArgb(255, 255, 255);
            p.Surface2 = Color.FromArgb(244, 246, 248);
            p.SurfaceHover = Color.FromArgb(233, 236, 239);
            p.Border = Color.FromArgb(217, 221, 225);
            p.BorderStrong = Color.FromArgb(201, 207, 214);
            p.Text = Color.FromArgb(25, 29, 35);
            p.TextMuted = Color.FromArgb(83, 92, 104);
            p.TextDim = Color.FromArgb(101, 110, 121);
            p.KeyBg = Color.FromArgb(255, 255, 255);
            p.KeyBorder = Color.FromArgb(203, 208, 215);

            p.AccentBlue = Color.FromArgb(36, 110, 186);
            p.AccentAmber = Color.FromArgb(172, 96, 5);
            p.AccentEmerald = Color.FromArgb(22, 132, 89);

            p.BlueBg = Color.FromArgb(231, 242, 255);
            p.BlueBgHover = Color.FromArgb(220, 235, 255);
            p.BlueBorder = Color.FromArgb(162, 199, 239);
            p.BlueText = Color.FromArgb(33, 104, 176);

            p.RedBg = Color.FromArgb(255, 241, 241);
            p.RedBgHover = Color.FromArgb(255, 230, 230);
            p.RedBorder = Color.FromArgb(234, 180, 180);
            p.RedText = Color.FromArgb(187, 60, 58);

            p.GoldText = Color.FromArgb(166, 92, 3);

            p.GreenBg = Color.FromArgb(227, 249, 238);
            p.GreenBorder = Color.FromArgb(162, 220, 195);
            p.GreenText = Color.FromArgb(20, 124, 84);

            p.AmberBg = Color.FromArgb(255, 242, 218);
            p.AmberBorder = Color.FromArgb(229, 190, 129);
            p.AmberText = Color.FromArgb(152, 87, 5);

            p.SwitchOff = Color.FromArgb(194, 199, 206);
            p.SwitchOn = Color.FromArgb(237, 161, 43);
            p.SwitchKnob = Color.FromArgb(255, 255, 255);

            p.SegBg = Color.FromArgb(233, 236, 239);
            return p;
        }
    }

    internal static class UiText
    {
#if LANG_EN
        public const string UiFontName = "Segoe UI";
        public const string MainWindowTitle = "Zero Hour · Community Trainer";
        public const string DefaultFooterMsg = "Hotkeys work while the game is in the foreground.";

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
        public const string F5Title = "General All-in-One";
        public const string BtnAddMoneyTitle = "Cash +200M";
        public const string BtnInfPowerTitle = "Inf. Power";
        public const string BtnFiveStarTitle = "5-Star General";
        public const string BtnGenPtsTitle = "Gen Points +25";

        public const string CardGlobalTitle = "Global Toggles";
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
        public const string BtnRestoreAll = "Restore All";
        public const string MsgRestoreNeedAttach = "generalszh.exe not attached; nothing to restore.";
        public const string MsgRestoredAll = "Restored all memory patches and locks.";

        public const string PillRankLabel = "Rank";
        public const string PillPowerLabel = "Power";
        public const string PillMoneyLabel = "Cash";

        public const string OfflineNotice = "Campaign / Skirmish only. Online play causes CRC desync.";
        public const string HintAttachedMatch = "Attached to TheSuperHackers generalszh.exe. Hotkeys are active when the game has focus.";
        public const string HintAttachedMenu = "Start a campaign or skirmish to see live resources in the top right.";
        public const string HintOrigExe = "Only supports TheSuperHackers generalszh.exe (not original)";
        public const string HintWaiting = "Requires TheSuperHackers generalszh.exe; hotkeys auto-unlock";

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

        public const string HelpTitle = "Guide & hotkey reference";
        public const string HelpCredit = "Author Mr.chen  ·  Reference Kayb.S";
        public const string HelpInfoTitle = "Requirements & usage";
        public const string HelpInfoHint = "Tested with weekly-2026-12-11 to 12-25";
        public const string HelpInfoRepoUrl = "https://github.com/TheSuperHackers/GeneralsGameCode";
        public const string HelpInfoProjectUrl = "https://github.com/Dreamry2C/GeneralsZH-Community-Trainer";
        public const string HelpAuthorBtn = "Author Mr.chen";
        public const string HelpRefLabel = "·  Reference Kayb.S";
        public const string HelpSecMain = "Main hotkeys";
        public const string HelpMainHint = "Active when the game has focus";
        public const string HelpSecSub = "Single-key shortcuts";
        public const string HelpSubHint = "Turn off single keys while typing";
        public const string HelpSecSound = "Audio cues";
        public const string HelpSoundHint = "Click a sound to preview it";
        public const string HelpBtnOk = "Got it";
        public const string HelpCopyAll = "Copy guide";
        public const string HelpCopied = "Copied";
        public const string HelpCopyFailed = "Copy failed";
        public const string HelpLinkFailed = "Unable to open your browser. Copy the link into the address bar.";
        public const string MenuCopy = "Copy (Ctrl+C)";
        public const string MenuSelectAll = "Select all (Ctrl+A)";

        public static string[,] GetHelpInfoRows()
        {
            return new string[,]
            {
                { "Target", "TheSuperHackers generalszh.exe only. Original Generals.exe is unsupported." },
                { "", HelpInfoRepoUrl },
                { "Setup", string.Format("Portable EXE. Click AOB in the status bar to check all {0} signatures.", (int)SignatureId.Count) },
                { "Scope", "Offline campaigns and skirmishes only. Multiplayer will desync." },
                { "Usage", "Click or drag to select targets. Exit to restore patches and fog of war." }
            };
        }

        public static string[,] GetHelpMainRows()
        {
            return new string[,]
            {
                { "F1", F1Title, "Full HP, invincibility, infinite ammo and 3 stars on next kill" },
                { "F2", F2Title, "Remove invincibility and reduce HP to 1" },
                { "F3", RowF3Title, "Complete buildings instantly at full HP" },
                { "F4", RowF4Title, "Fire without consuming ammunition" },
                { "F5", F5Title, "+200M cash, infinite power, max XP and +25 points" },
                { "F6", RowF6Title, "Toggle fog of war on your screen, even before a match" },
                { "F7", RowF7Title, "Show hidden enemies on the map and minimap locally" },
                { "Shift+F / S", RowProdTitle, "F for instant training and research, S for normal speed" },
                { "Shift+M", "Target scope", "Self or all players for F3, F4 and fast production" }
            };
        }

        public static string[,] GetHelpSubRows()
        {
            return new string[,]
            {
                { "[", "Full HP and invincibility", "Unit" },
                { "\\", "Infinite ammo", "Unit" },
                { "P", "3 stars on next kill", "Unit" },
                { ";", "Cash +200M", "Resource" },
                { "'", "Toggle infinite power", "Resource" },
                { ",", "Max XP for 5 stars", "Rank" },
                { ".", "+25 general upgrade points", "Rank" }
            };
        }

        public static string[,] GetHelpSoundCards()
        {
            return new string[,]
            {
                { "Confirm", "Enable or boost" },
                { "Restore", "Disable, clear or restore" },
                { "Alert", "No target or no match" }
            };
        }
#else
        public const string UiFontName = "Microsoft YaHei UI";
        public const string MainWindowTitle = "绝命时刻 · 社区版修改器";
        public const string DefaultFooterMsg = "游戏窗口位于前台时，快捷键生效。";

        public static readonly string[] ThemeItems = new string[] { "暗色", "亮色", "跟随系统" };
        public static readonly string[] ScopeItems = new string[] { "仅自己", "全局" };
        public static readonly string[] GenComboTags = new string[] { "金钱 +2 亿", "无限电力", "五星上将", "点数 +25" };

        public const string CardUnitTitle = "单位修改";
        public const string CardUnitSub = "左键选中 / 框选";
        public const string BtnClearTrackedFmt = "追踪 {0} · 清空";
        public const string MsgNeedAttach = "操作失败：尚未附加 generalszh.exe。";
        public const string MsgClearedTracked = "已清空单选强化追踪列表。";

        public const string F1Title = "单位强化";
        public const string F1Sub = "无敌满血 · 无限弹药 · 快速三星";
        public const string F2Title = "单位弱化";
        public const string F2Sub = "目标生命值降至 1";

        public const string ChipGodMode = "无敌满血";
        public const string ChipInfAmmo = "无限弹药";
        public const string ChipFastRank = "快速升三星";
        public const string ChipFastRankDesc = "下次击杀升三星";

        public const string CardGenTitle = "将军与资源";
        public const string F5Title = "将军一键强化";
        public const string BtnAddMoneyTitle = "金钱 +2 亿";
        public const string BtnInfPowerTitle = "无限电力";
        public const string BtnFiveStarTitle = "晋级五星上将";
        public const string BtnGenPtsTitle = "将军点数 +25";

        public const string CardGlobalTitle = "全局开关";
        public const string ScopeLabel = "生效对象";
        public const string ScopeSelfMsg = "Shift+M 生效对象：仅自己（作用于 F3 / F4 / 快速出兵与研发）";
        public const string ScopeAllMsg = "Shift+M 生效对象：全局（含电脑玩家，F6/F7 仅影响本机视野）";

        public const string RowF3Title = "建筑秒建";
        public const string RowF3Sub = "建筑立即完工并回满生命值";
        public const string RowF4Title = "弹药不减";
        public const string RowF4Sub = "武器弹药不消耗";
        public const string RowF6Title = "去除战争迷雾";
        public const string RowF6Sub = "开启全图视野，仅影响本机";
        public const string RowF7Title = "显示隐形单位";
        public const string RowF7Sub = "在地图与小地图上显示隐形敌军";
        public const string RowProdTitle = "快速出兵与研发";
        public const string RowProdSub = "训练单位和科技升级立即完成";

        public const string ChkSubHotkeys = "单键热键 [\\P;',.]";
        public const string ChkSubHotkeysOn = "已启用单键子热键";
        public const string ChkSubHotkeysOff = "已关闭单键子热键（防止聊天打字误触）";
        public const string ChkSound = "操作提示音";
        public const string ChkSoundOn = "已启用操作提示音";
        public const string ChkSoundOff = "已关闭操作提示音";
        public const string BtnRestoreAll = "一键还原";
        public const string MsgRestoreNeedAttach = "尚未附加 generalszh.exe，无需还原。";
        public const string MsgRestoredAll = "已还原全部代码补丁与锁定状态。";

        public const string PillRankLabel = "军衔";
        public const string PillPowerLabel = "电力";
        public const string PillMoneyLabel = "金钱";

        public const string OfflineNotice = "仅限单人战役 / 遭遇战（联机将触发 CRC 不同步）";
        public const string HintAttachedMatch = "已附加 TheSuperHackers 开源社区版 generalszh.exe，热键已解锁，游戏在前台时生效。";
        public const string HintAttachedMenu = "已附加 TheSuperHackers 开源社区版 generalszh.exe，热键已解锁。进入对局后显示资源。";
        public const string HintOrigExe = "仅支持 TheSuperHackers 开源社区版 generalszh.exe，请勿使用原版";
        public const string HintWaiting = "需 TheSuperHackers 开源社区版 generalszh.exe，附加后自动解锁热键";

        public const string MsgF3On = "F3 建筑秒建：已开启";
        public const string MsgF3Off = "F3 建筑秒建：已关闭并还原";
        public const string MsgF3Fail = "F3 建筑秒建操作失败：尚未附加游戏。";
        public const string MsgF4On = "F4 弹药不减：已开启";
        public const string MsgF4Off = "F4 弹药不减：已关闭并还原";
        public const string MsgF4Fail = "F4 弹药不减操作失败：尚未附加游戏。";
        public const string MsgF6On = "F6 去战争迷雾：已开启";
        public const string MsgF6Off = "F6 去战争迷雾：已关闭并还原";
        public const string MsgF6Fail = "F6 去战争迷雾操作失败：尚未附加游戏。";
        public const string MsgF7On = "F7 显示隐形：已开启（地图与小地图显示敌方隐形单位）";
        public const string MsgF7Off = "F7 显示隐形：已关闭并还原";
        public const string MsgF7Fail = "F7 显示隐形操作失败：尚未附加游戏。";
        public const string MsgProdOn = "Shift+F 快速出兵与研发：已开启";
        public const string MsgProdOff = "Shift+S 正常建造：已恢复";
        public const string MsgProdFail = "快速出兵与研发操作失败：尚未附加游戏。";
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
        public const string HelpCredit = "作者 Mr.chen  ·  参考 Kayb.S";
        public const string HelpInfoTitle = "运行要求与特性说明";
        public const string HelpInfoHint = "已测适配 weekly-2026-12-11 至 12-25";
        public const string HelpInfoRepoUrl = "https://github.com/TheSuperHackers/GeneralsGameCode";
        public const string HelpInfoProjectUrl = "https://github.com/Dreamry2C/GeneralsZH-Community-Trainer";
        public const string HelpAuthorBtn = "作者 Mr.chen";
        public const string HelpRefLabel = "·  参考 Kayb.S";
        public const string HelpSecMain = "主功能快捷键";
        public const string HelpMainHint = "游戏窗口位于前台时响应";
        public const string HelpSecSub = "单项微调快捷键";
        public const string HelpSubHint = "打字时可在主界面关闭「单键热键」";
        public const string HelpSecSound = "提示音说明";
        public const string HelpSoundHint = "点击下方卡片试听";
        public const string HelpBtnOk = "知道了";
        public const string HelpCopyAll = "复制全部说明";
        public const string HelpCopied = "已复制";
        public const string HelpCopyFailed = "复制失败";
        public const string HelpLinkFailed = "无法打开浏览器，请复制项目地址后手动打开。";
        public const string MenuCopy = "复制 (Ctrl+C)";
        public const string MenuSelectAll = "全选 (Ctrl+A)";

        public static string[,] GetHelpInfoRows()
        {
            return new string[,]
            {
                { "适配对象", "仅支持 TheSuperHackers 开源社区版 generalszh.exe，不支持原版 Generals.exe。" },
                { "", HelpInfoRepoUrl },
                { "技术特性", string.Format("单文件运行，自动定位特征码。点击底栏 AOB 可查看 {0} 个点位的匹配详情。", (int)SignatureId.Count) },
                { "使用范围", "仅限单人战役和离线遭遇战，联机使用会导致 CRC 不同步。" },
                { "操作说明", "左键点选或框选目标即可，无需双击。退出时自动还原补丁和战争迷雾。" }
            };
        }

        public static string[,] GetHelpMainRows()
        {
            return new string[,]
            {
                { "F1", F1Title, "无敌满血、无限弹药，下次击杀升至三星" },
                { "F2", F2Title, "取消无敌，选中目标的生命值降至 1" },
                { "F3", RowF3Title, "建筑立即完工并回满生命值" },
                { "F4", RowF4Title, "武器开火不消耗弹药" },
                { "F5", F5Title, "金钱 +2 亿、无限电力、五星上将、将军点数 +25" },
                { "F6", RowF6Title, "开局前后均可切换全图视野，仅影响本机" },
                { "F7", RowF7Title, "在本机地图和小地图上显示隐形敌军" },
                { "Shift+F / S", RowProdTitle, "Shift+F 立即完成出兵和研发，Shift+S 恢复正常速度" },
                { "Shift+M", "切换生效对象", "仅自己或全局（含电脑玩家），作用于 F3、F4 和出兵研发" }
            };
        }

        public static string[,] GetHelpSubRows()
        {
            return new string[,]
            {
                { "[", "无敌满血", "单位" },
                { "\\", "无限弹药", "单位" },
                { "P", "下次击杀升至三星", "单位" },
                { ";", "金钱 +2 亿", "资源" },
                { "'", "锁定 / 解锁无限电力", "资源" },
                { ",", "经验满后造兵或击杀升五星", "军衔" },
                { ".", "将军点数 +25", "军衔" }
            };
        }

        public static string[,] GetHelpSoundCards()
        {
            return new string[,]
            {
                { "启用提示音", "开启功能、强化或增加资源" },
                { "关闭提示音", "关闭功能、清空或一键还原" },
                { "操作警告音", "未附加、未选中或未进入战局" }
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

        // Match the HTML preview's 44% opacity on owner-drawn disabled controls.
        public static void DimDisabled(Graphics g, Color background, Rectangle bounds)
        {
            using (SolidBrush veil = new SolidBrush(Color.FromArgb(143, background)))
                g.FillRectangle(veil, bounds);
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

        protected override void OnEnabledChanged(EventArgs e)
        {
            base.OnEnabledChanged(e);
            _hoverIdx = -1;
            Cursor = Enabled ? Cursors.Hand : Cursors.Default;
            Invalidate();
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
            if (!Enabled || e.Button != MouseButtons.Left) return;
            base.OnMouseDown(e);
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
            using (StringFormat sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
            for (int i = 0; i < Items.Length; i++)
            {
                int sx = pad + (int)Math.Round(i * segW);
                int ex = pad + (int)Math.Round((i + 1) * segW);
                Rectangle sr = new Rectangle(sx, pad, Math.Max(1, ex - sx), dh - pad * 2);

                bool selected = (i == SelectedIndex);
                if (selected)
                {
                    UiDraw.FillRoundRect(g, Enabled ? Palette.SwitchOn : Palette.SwitchOff, sr, 5);
                }
                else if (Enabled && i == _hoverIdx)
                {
                    UiDraw.FillRoundRect(g, Palette.SurfaceHover, sr, 5);
                }

                Color fg = !selected ? Palette.TextMuted : Enabled ? Color.FromArgb(41, 32, 17) : Palette.Text;

                using (SolidBrush br = new SolidBrush(fg))
                {
                    g.DrawString(Items[i], Font, br, sr, sf);
                }
            }
            if (!Enabled) UiDraw.DimDisabled(g, Palette.WinBg, outer);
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

            if (_hover) UiDraw.FillRoundRect(g, Palette.SurfaceHover, new Rectangle(0, 0, dw, dh), 6);
            TrainerGlyph.Draw(g, Name, Palette.TextMuted, 6, (dh - 18) / 2, 18);
            using (SolidBrush br = new SolidBrush(Palette.Text))
            using (StringFormat sf = new StringFormat())
            {
                sf.LineAlignment = StringAlignment.Center;
                sf.FormatFlags = StringFormatFlags.NoWrap;
                g.DrawString(Text, Font, br, new RectangleF(30, 0, dw - 72, dh), sf);
            }
            UiDraw.DrawSwitch(g, Palette, new Rectangle(dw - 38, (dh - 18) / 2, 32, 18), Checked);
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

        protected override void OnEnabledChanged(EventArgs e)
        {
            base.OnEnabledChanged(e);
            _hover = _pressed = false;
            Cursor = Enabled ? Cursors.Hand : Cursors.Default;
            Invalidate();
        }

        protected override void OnClick(EventArgs e)
        {
            if (Enabled) base.OnClick(e);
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
            Rectangle bounds = new Rectangle(0, 0, dw, dh);
            PaintHandler(g, Palette, bounds, Enabled && _hover, Enabled && _pressed);
            if (!Enabled) UiDraw.DimDisabled(g, Parent is SurfaceBox ? Palette.Surface : Parent.BackColor, bounds);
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
            UiDraw.DrawRoundRect(g, Palette.Border, r, CornerRadius, 1.0f);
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

    internal sealed partial class MainForm : Form
    {
        private readonly GameTrainerBackend _backend = new GameTrainerBackend();
        private readonly SoundFeedback _sound = new SoundFeedback();
        private readonly Timer _timer = new Timer();
        private readonly Dictionary<int, bool> _prevKeys = new Dictionary<int, bool>();

        private ThemeMode _themeMode = ThemeMode.Dark;
        private ThemePalette _pal;
        private Icon _appIcon;

        private EdgePanel _titleBar;
        private EdgePanel _statusCard;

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

        private CustomCheck _chkSubHotkeys;
        private CustomCheck _chkSoundFeedback;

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
            AutoScaleMode = AutoScaleMode.None;
            ClientSize = new Size(1000, 798);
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
                _timer.Dispose();
                SystemEvents.UserPreferenceChanged -= OnSystemPreferenceChanged;
                _sound.Dispose();
                _backend.Dispose();
                _themeMenu.Dispose();
                _tips.Dispose();
                _bannerArt.Dispose();
                foreach (Font font in _viewFonts) font.Dispose();
            };
        }

        private void OnSystemPreferenceChanged(object sender, UserPreferenceChangedEventArgs e)
        {
            if (_themeMode == ThemeMode.FollowSystem && IsHandleCreated)
            {
                BeginInvoke(new MethodInvoker(delegate
                {
                    if (!IsDisposed && _themeMode == ThemeMode.FollowSystem)
                        ApplyTheme(ThemeMode.FollowSystem);
                }));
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
            Rectangle area = Screen.FromControl(this).WorkingArea;
            using (Graphics g = CreateGraphics())
            {
                float scale = Math.Min(g.DpiX / 96f, Math.Min((area.Width - 20f) / _baseClientSize.Width,
                                                           (area.Height - 20f) / _baseClientSize.Height));
                scale = Math.Max(0.72f, scale);
                ClientSize = new Size((int)Math.Round(_baseClientSize.Width * scale), (int)Math.Round(_baseClientSize.Height * scale));
                Location = new Point(area.Left + (area.Width - Width) / 2, area.Top + (area.Height - Height) / 2);
            }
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
            using (Pen borderPen = new Pen(_pal.WinBorder))
            {
                g.DrawRectangle(borderPen, 0, 0, Width - 1, Height - 1);
            }
        }

        private void OnTimerTick(object sender, EventArgs e)
        {
            bool attached = _backend.EnsureAttached();
            // A failed scan is expensive. Keep diagnostics responsive while waiting for a different build.
            _timer.Interval = attached ? 100 :
                _backend.AttachFailure == GameTrainerBackend.AttachFailureReason.IncompatibleZhExe ? 1800 : 400;
            string summary = AobDetailsForm.Summary(_backend);
            AobCompatLevel level = AobDetailsForm.GetLevel(_backend);
            bool reportChanged = summary != _aobSummary || level != _aobLevel;
            if (reportChanged)
            {
                _aobSummary = summary;
                _aobLevel = level;
                _aobButton.Invalidate();
                _statusCard.Invalidate();
            }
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
                    UpdateActionAvailability();
                    RefreshSwitches();
                    _btnClearTracked.Invalidate();
                    ResetKeyStates();
                    _dashboard.Invalidate();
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
            bool availabilityChanged = attachChanged || _inMatch != inMatch;
            bool statsChanged = availabilityChanged || (_liveMoney != money) || (_liveProd != prod) || (_liveCons != cons) || (_liveRank != rankLevel) || (_livePts != sciencePts) || (_liveSel != selCount);
            _inMatch = inMatch;
            _liveMoney = money;
            _liveProd = prod;
            _liveCons = cons;
            _liveRank = rankLevel;
            _livePts = sciencePts;
            _liveSel = selCount;

            if (availabilityChanged || reportChanged) UpdateActionAvailability();
            if (statsChanged)
            {
                _dashboard.Invalidate();
                _statusCard.Invalidate();
            }
            int tracked = _backend.InvincibleCount + _backend.AmmoTrackedCount;
            if (_lastTracked != tracked || statsChanged)
            {
                _lastTracked = tracked;
                _btnClearTracked.Invalidate();
            }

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

            if (IsKeyRising(VK_F1) && _cardUnit.Enabled) TriggerF1();
            if (IsKeyRising(VK_F2) && _cardUnit.Enabled) TriggerF2();
            if (IsKeyRising(VK_F3) && _rowFastBuild.Enabled) ToggleFastBuild();
            if (IsKeyRising(VK_F4) && _rowInfAmmo.Enabled) ToggleAmmoPatch();
            if (IsKeyRising(VK_F5) && _cardGen.Enabled) TriggerF5();
            if (IsKeyRising(VK_F6) && _rowRevealMap.Enabled) ToggleRevealMap();
            if (IsKeyRising(VK_F7) && _rowRevealStealth.Enabled) ToggleRevealStealth();

            bool fRising = IsKeyRising(VK_F);
            bool sRising = IsKeyRising(VK_S);
            bool mRising = IsKeyRising(VK_M);
            if (shiftDown && fRising && _rowFastProd.Enabled)
            {
                SetProductionState(true);
            }
            else if (shiftDown && sRising && _rowFastProd.Enabled)
            {
                SetProductionState(false);
            }
            if (shiftDown && mRising && _segScope.Enabled)
            {
                _segScope.SelectedIndex = (_segScope.SelectedIndex == 0) ? 1 : 0;
                bool selfOnly = (_segScope.SelectedIndex == 0);
                _backend.SelfOnlyScope = selfOnly;
                _segScope.Invalidate();
                SetMessage(selfOnly ? UiText.ScopeSelfMsg : UiText.ScopeAllMsg, false);
                _sound.PlayEnable();
            }

            if (!_chkSubHotkeys.Checked) return;

            if (_cardUnit.Enabled)
            {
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
            }
            if (_cardGen.Enabled)
            {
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
        }

        private string SwitchFailure(string detached)
        {
            if (!_backend.IsAttached) return detached;
            return _backend.GlobalSwitchesReady
                ? LabelFor("未能切换该功能，请检查游戏状态。", "Could not apply the change. Check the game state.")
                : LabelFor("该功能在当前版本不可用，请点击右下角 AOB 查看详情。", "This feature is unavailable on the current build. Click AOB for details.");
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
                SetMessage(SwitchFailure(UiText.MsgF3Fail), true);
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
                SetMessage(SwitchFailure(UiText.MsgF4Fail), true);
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
                SetMessage(SwitchFailure(UiText.MsgF6Fail), true);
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
                SetMessage(SwitchFailure(UiText.MsgF7Fail), true);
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
                SetMessage(SwitchFailure(UiText.MsgProdFail), true);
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
            _cardGlobal.Invalidate();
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
            _tips.SetToolTip(_bottomBar, text);
            _dashboard.Invalidate();
            _bottomBar.Invalidate();
            _cardGlobal.Invalidate();
            _statusCard.Invalidate();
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
                lines.Add(string.Format("Resolved: {0}/{1} (IsReady={2})", sigs.ResolvedCount, (int)SignatureId.Count, sigs.IsReady));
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
