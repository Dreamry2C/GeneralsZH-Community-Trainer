using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Media;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

namespace ZhCommunityTrainer
{
    internal static class NativeMethods
    {
        public const uint PROCESS_VM_READ = 0x0010;
        public const uint PROCESS_VM_WRITE = 0x0020;
        public const uint PROCESS_VM_OPERATION = 0x0008;
        public const uint PROCESS_QUERY_INFORMATION = 0x0400;
        public const uint PAGE_EXECUTE_READWRITE = 0x40;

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
        public uint MatchShroudW3DRender;

        public int ResolvedCount;
        public List<string> DiagnosticLines = new List<string>();

        public bool IsReady
        {
            get { return ResolvedCount == 8; }
        }
    }

    internal sealed class CodePatch
    {
        public string Name;
        public uint Address;
        public byte[] PatchedBytes;
        public byte[] OriginalBytes;
        public bool Applied;

        public CodePatch(string name, uint address, byte[] patchedBytes)
        {
            Name = name;
            Address = address;
            PatchedBytes = patchedBytes;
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
        public const string PatShroudW3DRender = "55 8B EC 83 EC 24 53 56 8B F1 89 75 F0 8B 46 18 85 C0 0F 84";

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

            set.MatchShroudW3DRender = FindUnique(codeBuf, codeBaseVa, "Shroud_W3DRender", PatShroudW3DRender, set.DiagnosticLines);
            if (set.MatchShroudW3DRender != 0) set.ResolvedCount++;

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

        public bool LockEnergy { get; set; }
        public bool FastBuildEnabled { get; private set; }
        public bool AmmoPatchEnabled { get; private set; }
        public bool ProductionPatchEnabled { get; private set; }
        public bool RevealMapEnabled { get; private set; }

        // Tracked objects: objPtr -> objId (validate objId before touching memory)
        private readonly Dictionary<uint, uint> _invincibleObjects = new Dictionary<uint, uint>();
        private readonly Dictionary<uint, uint> _ammoObjects = new Dictionary<uint, uint>();

        private readonly List<CodePatch> _fastBuildPatches = new List<CodePatch>();
        private readonly List<CodePatch> _ammoPatches = new List<CodePatch>();
        private readonly List<CodePatch> _productionPatches = new List<CodePatch>();
        private readonly List<CodePatch> _revealPatches = new List<CodePatch>();

        public int InvincibleCount { get { return _invincibleObjects.Count; } }
        public int AmmoTrackedCount { get { return _ammoObjects.Count; } }

        public bool IsAttached
        {
            get { return ProcessHandle != IntPtr.Zero && Signatures != null && Signatures.IsReady; }
        }

        public bool EnsureAttached()
        {
            if (ProcessHandle != IntPtr.Zero)
            {
                try
                {
                    Process p = Process.GetProcessById(AttachedPid);
                    if (!p.HasExited)
                    {
                        return Signatures != null && Signatures.IsReady;
                    }
                }
                catch
                {
                }
                Detach(false);
            }

            Process[] candidates = Process.GetProcessesByName("generalszh");
            if (candidates == null || candidates.Length == 0)
            {
                return false;
            }

            Process target = candidates[0];
            IntPtr hProc = NativeMethods.OpenProcess(
                NativeMethods.PROCESS_VM_READ | NativeMethods.PROCESS_VM_WRITE | NativeMethods.PROCESS_VM_OPERATION | NativeMethods.PROCESS_QUERY_INFORMATION,
                false,
                target.Id);
            if (hProc == IntPtr.Zero)
            {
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
                    return false;
                }

                uint textVa = modBase + textSec.VirtualAddress;
                int textSize = (int)Math.Max(textSec.VirtualSize, textSec.RawSize);
                if (textSize <= 0 || textSize > 32 * 1024 * 1024)
                {
                    NativeMethods.CloseHandle(hProc);
                    return false;
                }

                byte[] codeBuf = ReadMemoryChunked(hProc, textVa, textSize);
                SignatureSet sigs = SignatureDefinitions.ResolveFromBuffer(codeBuf, textVa);
                if (!sigs.IsReady)
                {
                    NativeMethods.CloseHandle(hProc);
                    return false;
                }

                AttachedPid = target.Id;
                ProcessHandle = hProc;
                Signatures = sigs;
                InitPatchLists();
                return true;
            }
            catch
            {
                NativeMethods.CloseHandle(hProc);
                return false;
            }
        }

        private void InitPatchLists()
        {
            _fastBuildPatches.Clear();
            _ammoPatches.Clear();
            _productionPatches.Clear();
            _revealPatches.Clear();

            _fastBuildPatches.Add(new CodePatch("DozerBuild_1", Signatures.MatchDozerBuild + 6, new byte[] { 0x90, 0x90, 0x90, 0x90 }));
            _fastBuildPatches.Add(new CodePatch("DozerBuild_2", Signatures.MatchDozerBuild + 35, new byte[] { 0x90, 0x90, 0x90, 0x90 }));

            _ammoPatches.Add(new CodePatch("WeaponAmmo_Dec", Signatures.MatchWeaponAmmo + 7, new byte[] { 0x90 }));

            _productionPatches.Add(new CodePatch("Production_Jne", Signatures.MatchProduction + 33, new byte[] { 0x90, 0x90, 0x90, 0x90, 0x90, 0x90 }));

            _revealPatches.Add(new CodePatch("Shroud_GetStatus", Signatures.MatchShroudGetStatus + 7, new byte[] { 0x90, 0x90 }));
            _revealPatches.Add(new CodePatch("Shroud_W3DRender", Signatures.MatchShroudW3DRender + 16, new byte[] { 0x31, 0xC0 }));
        }

        public void Detach(bool restorePatches)
        {
            if (restorePatches && ProcessHandle != IntPtr.Zero)
            {
                try { RestoreAll(false); } catch { }
            }

            _invincibleObjects.Clear();
            _ammoObjects.Clear();
            _fastBuildPatches.Clear();
            _ammoPatches.Clear();
            _productionPatches.Clear();
            _revealPatches.Clear();

            FastBuildEnabled = false;
            AmmoPatchEnabled = false;
            ProductionPatchEnabled = false;
            RevealMapEnabled = false;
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
            LockEnergy = true;
            uint player;
            if (!TryGetLocalPlayer(out player)) return false;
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
            if (!IsAttached)
            {
                FastBuildEnabled = false;
                return false;
            }
            if (ApplyPatchList(_fastBuildPatches, enable))
            {
                FastBuildEnabled = enable;
                return true;
            }
            return false;
        }

        public bool SetAmmoPatch(bool enable)
        {
            if (!IsAttached)
            {
                AmmoPatchEnabled = false;
                return false;
            }
            if (ApplyPatchList(_ammoPatches, enable))
            {
                AmmoPatchEnabled = enable;
                return true;
            }
            return false;
        }

        public bool SetProductionPatch(bool enable)
        {
            if (!IsAttached)
            {
                ProductionPatchEnabled = false;
                return false;
            }
            if (ApplyPatchList(_productionPatches, enable))
            {
                ProductionPatchEnabled = enable;
                return true;
            }
            return false;
        }

        public bool SetRevealMap(bool enable)
        {
            if (!IsAttached)
            {
                RevealMapEnabled = false;
                return false;
            }
            bool ok = ApplyPatchList(_revealPatches, enable);
            SetGlobalShroudFlag(!enable);
            if (ok)
            {
                RevealMapEnabled = enable;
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

            if (RevealMapEnabled)
            {
                SetGlobalShroudFlag(false);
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

        private void SetGlobalShroudFlag(bool shroudOn)
        {
            if (!IsAttached) return;
            uint gd;
            if (TryReadUInt32(Signatures.PtrTheWritableGlobalData, out gd) && IsValidUserPtr(gd))
            {
                WriteBytesProtected(gd + 0xA71, new byte[] { shroudOn ? (byte)1 : (byte)0 });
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
                TryLoadSystemDiang(out _enableStream, out _enablePlayer);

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

        private static bool TryLoadSystemDiang(out MemoryStream stream, out SoundPlayer player)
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
            PlayDiang();
        }

        public void PlayWeaken()
        {
            PlayDiang();
        }

        public void PlayDisable()
        {
            PlaySafe(_disablePlayer);
        }

        public void PlayWarn()
        {
            PlaySafe(_warnPlayer);
        }

        private void PlayDiang()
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

    internal sealed class MainForm : Form
    {
        private readonly GameTrainerBackend _backend = new GameTrainerBackend();
        private readonly SoundFeedback _sound = new SoundFeedback();
        private readonly Timer _timer = new Timer();
        private readonly Dictionary<int, bool> _prevKeys = new Dictionary<int, bool>();

        private Label _lblStatus;
        private Label _lblLive;
        private Label _lblMessage;

        private CheckBox _chkFastBuild;
        private CheckBox _chkAmmoGlobal;
        private CheckBox _chkRevealMap;
        private CheckBox _chkFastProduction;
        private CheckBox _chkLockEnergy;
        private CheckBox _chkSubHotkeys;
        private CheckBox _chkSoundFeedback;

        private Button _btnClearTracked;
        private bool _suppressUiEvents;

        private const int VK_SHIFT = 0x10;
        private const int VK_F1 = 0x70;
        private const int VK_F2 = 0x71;
        private const int VK_F3 = 0x72;
        private const int VK_F4 = 0x73;
        private const int VK_F5 = 0x74;
        private const int VK_F6 = 0x75;
        private const int VK_F = 0x46;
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
            Text = "绝命时刻 社区版修改器 (generalszh)";
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            Font = new Font("Microsoft YaHei UI", 9.0f);
            BackColor = Color.FromArgb(241, 245, 249);
            AutoScaleMode = AutoScaleMode.Dpi;
            ClientSize = new Size(480, 604);

            BuildUi();
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }

            _timer.Interval = 100;
            _timer.Tick += OnTimerTick;
            _timer.Start();

            FormClosing += delegate
            {
                _timer.Stop();
                _sound.Dispose();
                _backend.Dispose();
            };
        }

        private void BuildUi()
        {
            Panel banner = new Panel();
            banner.BackColor = Color.FromArgb(22, 37, 62);
            banner.Dock = DockStyle.Top;
            banner.Height = 56;
            Controls.Add(banner);

            Label lblTitle = new Label();
            lblTitle.Text = "命令与征服：将军 - 绝命时刻 社区版修改器";
            lblTitle.Font = new Font("Microsoft YaHei UI", 11.0f, FontStyle.Bold);
            lblTitle.ForeColor = Color.White;
            lblTitle.Location = new Point(14, 9);
            lblTitle.AutoSize = true;
            banner.Controls.Add(lblTitle);

            Label lblSub = new Label();
            lblSub.Text = "开源社区版 generalszh.exe · AOB 特征码自动定位";
            lblSub.Font = new Font("Microsoft YaHei UI", 8.25f);
            lblSub.ForeColor = Color.FromArgb(176, 198, 228);
            lblSub.Location = new Point(14, 33);
            lblSub.AutoSize = true;
            banner.Controls.Add(lblSub);

            Panel cardStatus = CreateCard(14, 64, 452, 50);
            Controls.Add(cardStatus);

            _lblStatus = new Label();
            _lblStatus.Text = "状态：等待 generalszh.exe 启动...";
            _lblStatus.Font = new Font("Microsoft YaHei UI", 9.0f, FontStyle.Bold);
            _lblStatus.ForeColor = Color.FromArgb(180, 90, 20);
            _lblStatus.Location = new Point(12, 7);
            _lblStatus.Size = new Size(428, 18);
            cardStatus.Controls.Add(_lblStatus);

            _lblLive = new Label();
            _lblLive.Text = "局内数据：等待进入战役或遭遇战...";
            _lblLive.Font = new Font("Microsoft YaHei UI", 8.5f);
            _lblLive.ForeColor = Color.FromArgb(71, 85, 105);
            _lblLive.Location = new Point(12, 27);
            _lblLive.Size = new Size(428, 18);
            cardStatus.Controls.Add(_lblLive);

            Panel cardUnit = CreateCard(14, 122, 452, 108);
            Controls.Add(cardUnit);
            AddCardHeader(cardUnit, "单位修改 · 先在游戏内选中单位或建筑");

            _btnClearTracked = CreateFlatButton(
                "清空追踪 (0)",
                332, 5, 108, 22,
                Color.FromArgb(248, 250, 252),
                Color.FromArgb(206, 214, 226),
                Color.FromArgb(71, 85, 105),
                false,
                delegate
                {
                    _backend.ClearTrackedObjects();
                    SetMessage("已清空单选强化追踪列表。", false);
                    _sound.PlayDisable();
                });
            _btnClearTracked.Font = new Font("Microsoft YaHei UI", 8.0f);
            cardUnit.Controls.Add(_btnClearTracked);

            Button btnF1 = CreateFlatButton(
                "F1  单位强化（无敌/弹药/三星）",
                12, 33, 210, 30,
                Color.FromArgb(232, 242, 255),
                Color.FromArgb(147, 190, 245),
                Color.FromArgb(20, 68, 138),
                true,
                delegate { TriggerF1(); });
            cardUnit.Controls.Add(btnF1);

            Button btnF2 = CreateFlatButton(
                "F2  单位弱化（降至 1 血）",
                230, 33, 210, 30,
                Color.FromArgb(254, 240, 242),
                Color.FromArgb(242, 178, 186),
                Color.FromArgb(153, 35, 52),
                true,
                delegate { TriggerF2(); });
            cardUnit.Controls.Add(btnF2);

            Color neutralBack = Color.FromArgb(248, 250, 252);
            Color neutralBorder = Color.FromArgb(206, 214, 226);
            Color neutralFore = Color.FromArgb(30, 41, 59);

            Button bInv = CreateFlatButton(
                "[  无敌满血",
                12, 70, 138, 26,
                neutralBack, neutralBorder, neutralFore, false,
                delegate
                {
                    int cnt = _backend.StrengthenSelected(true, false, false);
                    SetMessage(cnt > 0 ? string.Format("[ 选中 {0} 个单位已开启无敌满血", cnt) : "当前未选中单位", cnt == 0);
                    if (cnt > 0) _sound.PlayEnable();
                    else _sound.PlayWarn();
                });
            cardUnit.Controls.Add(bInv);

            Button bAmmo = CreateFlatButton(
                "\\  无限弹药",
                157, 70, 138, 26,
                neutralBack, neutralBorder, neutralFore, false,
                delegate
                {
                    int cnt = _backend.StrengthenSelected(false, true, false);
                    SetMessage(cnt > 0 ? string.Format("\\ 选中 {0} 个单位已开启无限弹药", cnt) : "当前未选中单位", cnt == 0);
                    if (cnt > 0) _sound.PlayEnable();
                    else _sound.PlayWarn();
                });
            cardUnit.Controls.Add(bAmmo);

            Button bRank = CreateFlatButton(
                "P  快速升三星",
                302, 70, 138, 26,
                neutralBack, neutralBorder, neutralFore, false,
                delegate
                {
                    int cnt = _backend.StrengthenSelected(false, false, true);
                    SetMessage(cnt > 0 ? string.Format("P 选中 {0} 个单位已设为下击杀升三星", cnt) : "当前未选中单位", cnt == 0);
                    if (cnt > 0) _sound.PlayEnable();
                    else _sound.PlayWarn();
                });
            cardUnit.Controls.Add(bRank);

            Panel cardGen = CreateCard(14, 238, 452, 108);
            Controls.Add(cardGen);
            AddCardHeader(cardGen, "将军与资源 · 进入局内后生效");

            Button btnF5 = CreateFlatButton(
                "F5  将军一键强化（+2亿金钱 · 无限电力 · 五星上将 · +25点数）",
                12, 33, 428, 30,
                Color.FromArgb(232, 248, 240),
                Color.FromArgb(134, 212, 173),
                Color.FromArgb(18, 102, 62),
                true,
                delegate { TriggerF5(); });
            cardGen.Controls.Add(btnF5);

            Button bMoney = CreateFlatButton(
                ";  金钱 +2亿",
                12, 70, 138, 26,
                neutralBack, neutralBorder, neutralFore, false,
                delegate { TriggerAddMoney(); });
            cardGen.Controls.Add(bMoney);

            Button bFiveStar = CreateFlatButton(
                ",  晋级五星上将",
                157, 70, 138, 26,
                neutralBack, neutralBorder, neutralFore, false,
                delegate
                {
                    bool ok = _backend.SetMaxGeneralSkillPoints();
                    SetMessage(ok ? ", 已填满将军经验，下一次建兵或击杀即升五星" : "操作失败：请先进入一局游戏。", !ok);
                    if (ok) _sound.PlayEnable();
                    else _sound.PlayWarn();
                });
            cardGen.Controls.Add(bFiveStar);

            Button bGenPts = CreateFlatButton(
                ".  将军点数 +25",
                302, 70, 138, 26,
                neutralBack, neutralBorder, neutralFore, false,
                delegate
                {
                    bool ok = _backend.AddGeneralPurchasePoints(25);
                    SetMessage(ok ? ". 已增加 25 将军升级点数" : "操作失败：请先进入一局游戏。", !ok);
                    if (ok) _sound.PlayEnable();
                    else _sound.PlayWarn();
                });
            cardGen.Controls.Add(bGenPts);

            Panel cardSwitch = CreateCard(14, 354, 452, 152);
            Controls.Add(cardSwitch);
            AddCardHeader(cardSwitch, "全局开关 · 勾选生效，取消即还原");

            _chkFastBuild = AddSwitchRow(cardSwitch, "F3", "快速建设（建筑秒建且满血）", 32, delegate
            {
                if (_suppressUiEvents) return;
                if (!_backend.SetFastBuild(_chkFastBuild.Checked))
                {
                    SyncCheckBoxes();
                    SetMessage("F3 快速建设操作失败：尚未附加游戏。", true);
                    _sound.PlayWarn();
                }
                else
                {
                    SetMessage(_chkFastBuild.Checked ? "F3 快速建设：已开启" : "F3 快速建设：已关闭", false);
                    if (_chkFastBuild.Checked) _sound.PlayEnable();
                    else _sound.PlayDisable();
                }
            });

            _chkAmmoGlobal = AddSwitchRow(cardSwitch, "F4", "弹药不减（全局武器弹药不消耗）", 55, delegate
            {
                if (_suppressUiEvents) return;
                if (!_backend.SetAmmoPatch(_chkAmmoGlobal.Checked))
                {
                    SyncCheckBoxes();
                    SetMessage("F4 弹药不减操作失败：尚未附加游戏。", true);
                    _sound.PlayWarn();
                }
                else
                {
                    SetMessage(_chkAmmoGlobal.Checked ? "F4 全局弹药不减：已开启" : "F4 全局弹药不减：已关闭", false);
                    if (_chkAmmoGlobal.Checked) _sound.PlayEnable();
                    else _sound.PlayDisable();
                }
            });

            _chkRevealMap = AddSwitchRow(cardSwitch, "F6", "去战争迷雾（全图视野随时开关）", 78, delegate
            {
                if (_suppressUiEvents) return;
                if (!_backend.SetRevealMap(_chkRevealMap.Checked))
                {
                    SyncCheckBoxes();
                    SetMessage("F6 去战争迷雾操作失败：尚未附加游戏。", true);
                    _sound.PlayWarn();
                }
                else
                {
                    SetMessage(_chkRevealMap.Checked ? "F6 去战争迷雾：已开启" : "F6 去战争迷雾：已关闭", false);
                    if (_chkRevealMap.Checked) _sound.PlayEnable();
                    else _sound.PlayDisable();
                }
            });

            _chkFastProduction = AddSwitchRow(cardSwitch, "Shift+F/S", "快速建造（出兵与科技升级秒完成）", 101, delegate
            {
                if (_suppressUiEvents) return;
                if (!_backend.SetProductionPatch(_chkFastProduction.Checked))
                {
                    SyncCheckBoxes();
                    SetMessage("快速建造操作失败：尚未附加游戏。", true);
                    _sound.PlayWarn();
                }
                else
                {
                    SetMessage(_chkFastProduction.Checked ? "Shift+F 快速建造：已开启" : "Shift+S 正常建造：已恢复", false);
                    if (_chkFastProduction.Checked) _sound.PlayEnable();
                    else _sound.PlayDisable();
                }
            });

            _chkLockEnergy = AddSwitchRow(cardSwitch, "'", "锁定无限电力（电力恒定 +9999）", 124, delegate
            {
                if (_suppressUiEvents) return;
                _backend.LockEnergy = _chkLockEnergy.Checked;
                SetMessage(_chkLockEnergy.Checked ? "' 已开启锁定无限电力" : "' 已取消锁定电力", false);
                if (_chkLockEnergy.Checked) _sound.PlayEnable();
                else _sound.PlayDisable();
            });

            _chkSubHotkeys = new CheckBox();
            _chkSubHotkeys.Text = "启用单键子热键 ([ \\ P ; ' , .)";
            _chkSubHotkeys.ForeColor = Color.FromArgb(51, 65, 85);
            _chkSubHotkeys.Checked = true;
            _chkSubHotkeys.Location = new Point(16, 514);
            _chkSubHotkeys.Size = new Size(256, 22);
            Controls.Add(_chkSubHotkeys);

            _chkSoundFeedback = new CheckBox();
            _chkSoundFeedback.Text = "启用操作生效提示音";
            _chkSoundFeedback.ForeColor = Color.FromArgb(51, 65, 85);
            _chkSoundFeedback.Checked = true;
            _chkSoundFeedback.Location = new Point(282, 514);
            _chkSoundFeedback.Size = new Size(184, 22);
            _chkSoundFeedback.CheckedChanged += delegate
            {
                _sound.Enabled = _chkSoundFeedback.Checked;
                if (_chkSoundFeedback.Checked)
                {
                    _sound.PlayEnable();
                }
            };
            Controls.Add(_chkSoundFeedback);

            Button btnHelp = CreateFlatButton(
                "使用说明",
                14, 540, 220, 28,
                Color.White,
                Color.FromArgb(200, 210, 224),
                Color.FromArgb(30, 41, 59),
                false,
                delegate { ShowHelpDialog(); });
            Controls.Add(btnHelp);

            Button btnRestoreAll = CreateFlatButton(
                "一键还原全部",
                246, 540, 220, 28,
                Color.White,
                Color.FromArgb(200, 210, 224),
                Color.FromArgb(180, 50, 50),
                false,
                delegate
                {
                    _backend.RestoreAll(false);
                    SyncCheckBoxes();
                    SetMessage("已还原全部代码补丁与锁定状态。", false);
                    _sound.PlayDisable();
                });
            Controls.Add(btnRestoreAll);

            Panel footer = new Panel();
            footer.BackColor = Color.FromArgb(230, 236, 244);
            footer.Dock = DockStyle.Bottom;
            footer.Height = 26;
            footer.Paint += delegate(object sender, PaintEventArgs e)
            {
                using (Pen pen = new Pen(Color.FromArgb(207, 216, 229)))
                {
                    e.Graphics.DrawLine(pen, 0, 0, footer.Width, 0);
                }
            };
            Controls.Add(footer);

            _lblMessage = new Label();
            _lblMessage.Text = "提示：仅限单人战役/遭遇战使用，联机改动会触发不同步。";
            _lblMessage.Font = new Font("Microsoft YaHei UI", 8.25f);
            _lblMessage.ForeColor = Color.FromArgb(71, 85, 105);
            _lblMessage.Location = new Point(14, 5);
            _lblMessage.Size = new Size(452, 16);
            footer.Controls.Add(_lblMessage);
        }

        private Panel CreateCard(int x, int y, int w, int h)
        {
            Panel card = new Panel();
            card.BackColor = Color.White;
            card.Location = new Point(x, y);
            card.Size = new Size(w, h);
            card.Paint += delegate(object sender, PaintEventArgs e)
            {
                using (Pen pen = new Pen(Color.FromArgb(216, 224, 234)))
                {
                    e.Graphics.DrawRectangle(pen, 0, 0, card.Width - 1, card.Height - 1);
                }
            };
            return card;
        }

        private void AddCardHeader(Panel card, string title)
        {
            Label lbl = new Label();
            lbl.Text = title;
            lbl.Font = new Font("Microsoft YaHei UI", 8.75f, FontStyle.Bold);
            lbl.ForeColor = Color.FromArgb(30, 58, 95);
            lbl.Location = new Point(12, 8);
            lbl.Size = new Size(316, 18);
            card.Controls.Add(lbl);
        }

        private Button CreateFlatButton(
            string text,
            int x,
            int y,
            int w,
            int h,
            Color backColor,
            Color borderColor,
            Color foreColor,
            bool bold,
            EventHandler onClick)
        {
            Button btn = new Button();
            btn.Text = text;
            btn.Location = new Point(x, y);
            btn.Size = new Size(w, h);
            btn.FlatStyle = FlatStyle.Flat;
            btn.FlatAppearance.BorderSize = 1;
            btn.FlatAppearance.BorderColor = borderColor;
            btn.FlatAppearance.MouseOverBackColor = ControlPaint.Dark(backColor, 0.03f);
            btn.BackColor = backColor;
            btn.ForeColor = foreColor;
            btn.Font = bold ? new Font("Microsoft YaHei UI", 9.0f, FontStyle.Bold) : new Font("Microsoft YaHei UI", 8.75f);
            btn.TextAlign = ContentAlignment.MiddleCenter;
            btn.UseVisualStyleBackColor = false;
            btn.TabStop = false;
            btn.Cursor = Cursors.Hand;
            btn.Click += onClick;
            return btn;
        }

        private CheckBox AddSwitchRow(Panel card, string hotkey, string desc, int y, EventHandler onChecked)
        {
            Label keyCap = new Label();
            keyCap.Text = hotkey;
            keyCap.Location = new Point(12, y + 1);
            keyCap.Size = new Size(76, 19);
            keyCap.BackColor = Color.FromArgb(238, 242, 248);
            keyCap.ForeColor = Color.FromArgb(51, 65, 85);
            keyCap.Font = new Font("Microsoft YaHei UI", 8.0f, FontStyle.Bold);
            keyCap.TextAlign = ContentAlignment.MiddleCenter;
            keyCap.Paint += delegate(object sender, PaintEventArgs e)
            {
                using (Pen pen = new Pen(Color.FromArgb(206, 214, 226)))
                {
                    e.Graphics.DrawRectangle(pen, 0, 0, keyCap.Width - 1, keyCap.Height - 1);
                }
            };
            card.Controls.Add(keyCap);

            CheckBox chk = new CheckBox();
            chk.Text = desc;
            chk.Location = new Point(96, y);
            chk.Size = new Size(344, 21);
            chk.BackColor = Color.White;
            chk.ForeColor = Color.FromArgb(30, 41, 59);
            chk.CheckedChanged += onChecked;
            card.Controls.Add(chk);
            return chk;
        }

        private void OnTimerTick(object sender, EventArgs e)
        {
            bool attached = _backend.EnsureAttached();
            if (!attached)
            {
                _lblStatus.Text = "状态：等待 generalszh.exe 启动...";
                _lblStatus.ForeColor = Color.FromArgb(180, 90, 20);
                _lblLive.Text = "局内数据：等待游戏运行（需开源社区版 generalszh.exe）";
                SyncCheckBoxes();
                return;
            }

            _lblStatus.Text = string.Format(
                "状态：已附加 generalszh.exe (PID: {0}) | 特征码 {1}/8 就绪",
                _backend.AttachedPid,
                _backend.Signatures.ResolvedCount);
            _lblStatus.ForeColor = Color.FromArgb(20, 125, 55);

            _backend.TickMaintenance();

            uint money;
            int prod, cons, rankLevel, sciencePts, selCount;
            if (_backend.TryReadPlayerStats(out money, out prod, out cons, out rankLevel, out sciencePts, out selCount))
            {
                _lblLive.Text = string.Format(
                    "金钱: {0} | 电力: {1}/{2} | 等级: {3} 星 | 点数: {4} | 选中: {5}",
                    money, prod, cons, rankLevel, sciencePts, selCount);
            }
            else
            {
                _lblLive.Text = "局内数据：主菜单中（进入单人战役/遭遇战后显示）";
            }

            _btnClearTracked.Text = string.Format("清空追踪 ({0}+{1})", _backend.InvincibleCount, _backend.AmmoTrackedCount);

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

            if (IsKeyRising(VK_F3))
            {
                bool target = !_backend.FastBuildEnabled;
                if (_backend.SetFastBuild(target))
                {
                    SyncCheckBoxes();
                    SetMessage(target ? "F3 快速建设：已开启" : "F3 快速建设：已关闭", false);
                    if (target) _sound.PlayEnable();
                    else _sound.PlayDisable();
                }
                else
                {
                    SetMessage("F3 快速建设操作失败：尚未附加游戏。", true);
                    _sound.PlayWarn();
                }
            }

            if (IsKeyRising(VK_F4))
            {
                bool target = !_backend.AmmoPatchEnabled;
                if (_backend.SetAmmoPatch(target))
                {
                    SyncCheckBoxes();
                    SetMessage(target ? "F4 全局弹药不减：已开启" : "F4 全局弹药不减：已关闭", false);
                    if (target) _sound.PlayEnable();
                    else _sound.PlayDisable();
                }
                else
                {
                    SetMessage("F4 弹药不减操作失败：尚未附加游戏。", true);
                    _sound.PlayWarn();
                }
            }

            if (IsKeyRising(VK_F5)) TriggerF5();

            if (IsKeyRising(VK_F6))
            {
                bool target = !_backend.RevealMapEnabled;
                if (_backend.SetRevealMap(target))
                {
                    SyncCheckBoxes();
                    SetMessage(target ? "F6 去战争迷雾：已开启" : "F6 去战争迷雾：已关闭", false);
                    if (target) _sound.PlayEnable();
                    else _sound.PlayDisable();
                }
                else
                {
                    SetMessage("F6 去战争迷雾操作失败：尚未附加游戏。", true);
                    _sound.PlayWarn();
                }
            }

            bool fRising = IsKeyRising(VK_F);
            bool sRising = IsKeyRising(VK_S);
            if (shiftDown && fRising)
            {
                if (_backend.SetProductionPatch(true))
                {
                    SyncCheckBoxes();
                    SetMessage("Shift+F 快速建造：已开启", false);
                    _sound.PlayEnable();
                }
                else
                {
                    SetMessage("快速建造操作失败：尚未附加游戏。", true);
                    _sound.PlayWarn();
                }
            }
            else if (shiftDown && sRising)
            {
                if (_backend.SetProductionPatch(false))
                {
                    SyncCheckBoxes();
                    SetMessage("Shift+S 正常建造：已恢复", false);
                    _sound.PlayDisable();
                }
                else
                {
                    SetMessage("快速建造操作失败：尚未附加游戏。", true);
                    _sound.PlayWarn();
                }
            }

            if (!_chkSubHotkeys.Checked) return;

            if (IsKeyRising(VK_OEM_4))
            {
                int cnt = _backend.StrengthenSelected(true, false, false);
                SetMessage(cnt > 0 ? string.Format("[ 选中 {0} 个单位已开启无敌满血", cnt) : "[ 当前未选中单位", cnt == 0);
                if (cnt > 0) _sound.PlayEnable();
                else _sound.PlayWarn();
            }
            if (IsKeyRising(VK_OEM_5))
            {
                int cnt = _backend.StrengthenSelected(false, true, false);
                SetMessage(cnt > 0 ? string.Format("\\ 选中 {0} 个单位已开启无限弹药", cnt) : "\\ 当前未选中单位", cnt == 0);
                if (cnt > 0) _sound.PlayEnable();
                else _sound.PlayWarn();
            }
            if (IsKeyRising(VK_P))
            {
                int cnt = _backend.StrengthenSelected(false, false, true);
                SetMessage(cnt > 0 ? string.Format("P 选中 {0} 个单位已设为快速三星", cnt) : "P 当前未选中单位", cnt == 0);
                if (cnt > 0) _sound.PlayEnable();
                else _sound.PlayWarn();
            }
            if (IsKeyRising(VK_OEM_1))
            {
                TriggerAddMoney();
            }
            if (IsKeyRising(VK_OEM_7))
            {
                _backend.LockEnergy = !_backend.LockEnergy;
                SyncCheckBoxes();
                SetMessage(_backend.LockEnergy ? "' 已开启锁定无限电力" : "' 已取消锁定电力", false);
                if (_backend.LockEnergy) _sound.PlayEnable();
                else _sound.PlayDisable();
            }
            if (IsKeyRising(VK_OEM_COMMA))
            {
                bool ok = _backend.SetMaxGeneralSkillPoints();
                SetMessage(ok ? ", 已填满将军经验（下一次建兵/击杀晋级五星）" : ", 请先进入一局游戏", !ok);
                if (ok) _sound.PlayEnable();
                else _sound.PlayWarn();
            }
            if (IsKeyRising(VK_OEM_PERIOD))
            {
                bool ok = _backend.AddGeneralPurchasePoints(25);
                SetMessage(ok ? ". 已增加 25 将军升级点数" : ". 请先进入一局游戏", !ok);
                if (ok) _sound.PlayEnable();
                else _sound.PlayWarn();
            }
        }

        private void TriggerF1()
        {
            int cnt = _backend.StrengthenSelected(true, true, true);
            SetMessage(cnt > 0 ? string.Format("F1 单位强化成功：已强化选中的 {0} 个目标", cnt) : "F1 单位强化：请先选中单位或建筑", cnt == 0);
            if (cnt > 0) _sound.PlayEnable();
            else _sound.PlayWarn();
        }

        private void TriggerF2()
        {
            int cnt = _backend.WeakenSelected();
            SetMessage(cnt > 0 ? string.Format("F2 单位弱化成功：已将 {0} 个目标降至 1 血", cnt) : "F2 单位弱化：请先选中目标单位或建筑", cnt == 0);
            if (cnt > 0) _sound.PlayWeaken();
            else _sound.PlayWarn();
        }

        private void TriggerF5()
        {
            bool ok = _backend.ApplyGeneralCombo();
            SyncCheckBoxes();
            SetMessage(ok ? "F5 将军强化：已增加 2 亿金钱 + 无限电力 + 五星上将 + 25 点数" : "F5 将军强化：已开启无限电力，请进入游戏局内生效", !ok);
            if (ok) _sound.PlayEnable();
            else _sound.PlayWarn();
        }

        private void TriggerAddMoney()
        {
            bool ok = _backend.AddMoney(GameTrainerBackend.DefaultGrantMoney);
            SetMessage(ok ? "; 已增加 200,000,000 金钱（不锁定，自然消耗）" : "; 操作失败：请先进入一局游戏。", !ok);
            if (ok) _sound.PlayEnable();
            else _sound.PlayWarn();
        }

        private void SyncCheckBoxes()
        {
            _suppressUiEvents = true;
            try
            {
                _chkFastBuild.Checked = _backend.FastBuildEnabled;
                _chkAmmoGlobal.Checked = _backend.AmmoPatchEnabled;
                _chkRevealMap.Checked = _backend.RevealMapEnabled;
                _chkFastProduction.Checked = _backend.ProductionPatchEnabled;
                _chkLockEnergy.Checked = _backend.LockEnergy;
            }
            finally
            {
                _suppressUiEvents = false;
            }
        }

        private void SetMessage(string text, bool isWarning)
        {
            _lblMessage.Text = text;
            _lblMessage.ForeColor = isWarning ? Color.FromArgb(180, 75, 20) : Color.FromArgb(30, 100, 160);
        }

        private void ShowHelpDialog()
        {
            string help =
                "【命令与征服：将军 - 绝命时刻 社区版修改器 使用说明】\r\n\r\n" +
                "1. 仅支持开源社区版 generalszh.exe（建议 2026-12-04 及相近周更版），无需安装任何运行库或外置文件。\r\n" +
                "2. 请仅在【单人战役 / 遭遇战】中使用，联机模式下修改内存会立即触发 CRC 不同步。\r\n" +
                "3. 选中强化/弱化无需双击，直接在游戏内左键选中单位或框选多单位后按热键即可。\r\n" +
                "4. 主功能快捷键（仅在游戏窗口位于前台时响应）：\r\n" +
                "   F1         单位强化（无敌满血 + 无限弹药 + 下次击杀直达三星）\r\n" +
                "   F2         单位弱化（选中敌我目标降至 1 血并取消无敌）\r\n" +
                "   F3         快速建设开关（建造建筑秒完成且直接满血）\r\n" +
                "   F4         弹药不减开关（全局生效）\r\n" +
                "   F5         将军强化（增加 2 亿金钱 + 无限电 + 快速五星上将 + 25将军点数）\r\n" +
                "   F6         去战争迷雾开关（开局前后均可随时开关）\r\n" +
                "   Shift+F    开启快速建造（出兵和科技升级秒完成）\r\n" +
                "   Shift+S    恢复正常建造\r\n\r\n" +
                "5. 单项微调快捷键（可在界面底部关闭，防与聊天打字冲突）：\r\n" +
                "   [          选中单位无敌满血\r\n" +
                "   \\          选中单位无限弹药\r\n" +
                "   P          选中单位快速升级\r\n" +
                "   ;          增加 200,000,000 金钱（不锁定，可自然消耗）\r\n" +
                "   '          锁定/解锁无限电力\r\n" +
                "   ,          快速晋级五星上将（下次建兵或击杀触发）\r\n" +
                "   .          +25 将军升级点数\r\n\r\n" +
                "6. 关闭修改器时会自动把所有改过的游戏代码字节与迷雾状态还原。\r\n" +
                "7. 操作生效提示音（可在界面底部开关）：\r\n" +
                "   系统 diang 音   开启功能 / 单位强化与弱化 / 将军强化 / 增加金钱生效\r\n" +
                "   下行双音       关闭开关 / Shift+S / 清空追踪 / 一键还原\r\n" +
                "   低音提示       当前未选中单位，或尚未附加游戏/未进入局内";

            MessageBox.Show(this, help, "使用说明", MessageBoxButtons.OK, MessageBoxIcon.Information);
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
                lines.Add(string.Format("Resolved: {0}/8 (IsReady={1})", sigs.ResolvedCount, sigs.IsReady));
                lines.AddRange(sigs.DiagnosticLines);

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
