// Original CyaTech adapter for the game-specific GLM project.
// No game archive, executable or unmodified font asset is embedded.
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

internal sealed class CouncilArchive {
    const int Header = 520, Step = 524;
    internal static readonly UTF8Encoding Utf = new UTF8Encoding(false, true);
    readonly byte[] bytes;
    readonly List<string> order = new List<string>();
    readonly Dictionary<string, Segment> spans = new Dictionary<string, Segment>(StringComparer.Ordinal);
    struct Segment {
        internal int pos, size;
        internal Segment(int start, int count) {pos = start; size = count;}
    }
    internal IEnumerable<string> Names { get { return order.AsReadOnly(); } }
    internal bool Contains(string key) { return spans.ContainsKey(key); }
    internal static void Need(bool ok, string why) {
        if (!ok) throw new InvalidDataException(why);
    }
    internal CouncilArchive(byte[] blob) {
        bytes = blob;
        Need(BitConverter.IsLittleEndian && bytes.Length >= Header && BitConverter.ToUInt32(blob, 0) == 0x01439855, Patch.Local("CPK 文件头不符","Invalid CPK header."));
        int n = BitConverter.ToInt32(blob, 4);
        Need(n > 0 && n <= 100000 && n <= (blob.Length - Header) / Step, Patch.Local("CPK 目录长度异常","Invalid CPK directory length."));
        int cur = Header + n * Step;
        for (int i = 0; i < n; ++i) {
            int p = Header + i * Step;
            int size = BitConverter.ToInt32(blob, p);
            long off = BitConverter.ToInt64(blob, p + 4);
            int start = p + 12, end = Array.IndexOf<byte>(blob, 0, start, 512);
            string path = Utf.GetString(blob, start, end < 0 ? 512 : end - start);
            Need(off == cur && size >= 0 && size <= blob.Length - cur, Patch.Local("CPK 条目越界或不连续 ","CPK entry is out of bounds or non-contiguous: ") + path);
            Need(path.Length > 0 && !spans.ContainsKey(path), Patch.Local("CPK 路径为空或重复 ","CPK path is empty or duplicated: ") + path);
            // Internal names never become operating-system paths.
            spans.Add(path, new Segment(cur, size));
            order.Add(path);
            cur += size;
        }
        Need(cur == blob.Length, Patch.Local("CPK 尾部出现未识别数据","Unrecognized data at the end of the CPK archive."));
    }
    internal byte[] Read(string name) {
        Segment s;
        Need(spans.TryGetValue(name, out s), Patch.Local("CPK 找不到成员 ","CPK member not found: ") + name);
        var b = new byte[s.size];
        Buffer.BlockCopy(bytes, s.pos, b, 0, s.size);
        return b;
    }
    internal byte[] Overlay(Dictionary<string,byte[]> edits, int maxSize) {
        // Mirror trial.overlay. A standalone CPK contains just the changed members,
        // with names encoded afresh and all unused bytes in those name slots cleared.
        var changed = new List<string>();
        long length = Header;
        foreach (var item in edits) {
            Need(spans.ContainsKey(item.Key) && item.Value != null, Patch.Local("待替换 CPK 项不匹配 ","CPK replacement entry does not match: ") + item.Key);
        }
        foreach (string path in order) {
            byte[] v;
            if (!edits.TryGetValue(path, out v)) continue;
            Segment s = spans[path];
            bool same = s.size == v.Length;
            for (int k = 0; same && k < v.Length; ++k) same = bytes[s.pos+k] == v[k];
            if (same) continue;
            length += Step + (long)v.Length;
            Need(length <= maxSize, Patch.Local("叠加包超过容量","Overlay package exceeds the size limit."));
            changed.Add(path);
        }
        Need(changed.Count > 0, Patch.Local("未检测到可写入叠加包的变化，请检查游戏是否已被修改。","No changes are available for the overlay package. Check whether the game has already been modified."));
        var result = new byte[(int)length];
        Buffer.BlockCopy(bytes, 0, result, 0, Header);
        Buffer.BlockCopy(BitConverter.GetBytes(changed.Count), 0, result, 4, 4);
        int cur = Header + changed.Count * Step;
        for (int i = 0; i < changed.Count; ++i) {
            string key = changed[i];
            byte[] v = edits[key], name = Utf.GetBytes(key);
            Need(name.Length <= 512, Patch.Local("成员名称过长","Member name is too long."));
            int p = Header + i * Step;
            Buffer.BlockCopy(BitConverter.GetBytes(v.Length), 0, result, p, 4);
            Buffer.BlockCopy(BitConverter.GetBytes((long)cur), 0, result, p + 4, 8);
            Buffer.BlockCopy(name, 0, result, p + 12, name.Length);
            Buffer.BlockCopy(v, 0, result, cur, v.Length);
            cur += v.Length;
        }
        Need(cur == result.Length, Patch.Local("CPK 重建长度不符","Rebuilt CPK size mismatch."));
        var reopened = new CouncilArchive(result);
        for (int i = 0; i < changed.Count; ++i) {
            string key = changed[i];
            Need(reopened.order[i] == key, Patch.Local("CPK 重建顺序不符","Rebuilt CPK entry order mismatch."));
            Segment s = reopened.spans[key];
            byte[] v = edits[key];
            Need(s.size == v.Length, Patch.Local("CPK 重建成员长度不符 ","Rebuilt CPK member length mismatch: ") + key);
            for (int k = 0; k < v.Length; k++)
                if (v[k] != result[s.pos+k]) throw new InvalidDataException(Patch.Local("CPK 重建成员内容不符 ","Rebuilt CPK member content mismatch: ") + key);
        }
        return result;
    }
}
