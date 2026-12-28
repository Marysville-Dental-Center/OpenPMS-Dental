// Which new row of the direct side is which new row of the routed one.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;

namespace ApiTrialTests {
	///<summary>Kept from one action to the next, until both databases are reset.</summary>
	public sealed class KeyPairs {
		private readonly Dictionary<string,Dictionary<string,string>> _dictAToB=new Dictionary<string,Dictionary<string,string>>(StringComparer.Ordinal);
		///<summary>The new keys of each side without a partner: "A" or "B", a space, the table, a space, the key.</summary>
		private readonly HashSet<string> _hashSetUnpaired=new HashSet<string>(StringComparer.Ordinal);
		///<summary>Every key a new row got, of whatever table.</summary>
		private readonly HashSet<string> _hashSetNewA=new HashSet<string>(StringComparer.Ordinal);
		private readonly HashSet<string> _hashSetNewB=new HashSet<string>(StringComparer.Ordinal);
		private readonly HashSet<string> _hashSetPairedB=new HashSet<string>(StringComparer.Ordinal);
		private readonly Dictionary<string,string> _dictRandomAToB=new Dictionary<string,string>(StringComparer.Ordinal);

		///<summary>The two sides' times of one write, where they are not the same second. A later action may copy a stored time.</summary>
		private readonly HashSet<(string TimeA,string TimeB)> _hashSetTimes=new HashSet<(string TimeA,string TimeB)>();

		///<summary>What was known before, for rows that neither database has any more; null for none.</summary>
		private readonly KeyPairs? _keyPairsBefore;

		public KeyPairs(KeyPairs? keyPairsBefore=null) {
			_keyPairsBefore=keyPairsBefore;
		}

		public void Pair(string table,string keyA,string keyB) {
			if(!_dictAToB.TryGetValue(table,out Dictionary<string,string>? dictKeys)) {
				_dictAToB[table]=dictKeys=new Dictionary<string,string>(StringComparer.Ordinal);
			}
			dictKeys[keyA]=keyB;
			_hashSetPairedB.Add(table+" "+keyB);
			_hashSetUnpaired.Remove("A "+table+" "+keyA);
			_hashSetUnpaired.Remove("B "+table+" "+keyB);
		}

		///<summary>The routed side deleted a row and wrote it again: its partner's partner has another key now.</summary>
		public void FollowB(string table,string keyB,string keyBNew) {
			string? keyA=_dictAToB.TryGetValue(table,out Dictionary<string,string>? dictKeys) ? dictKeys.FirstOrDefault(x => x.Value==keyB).Key : null;
			if(keyA==null && IsNew(false,table,keyB)) {
				return;//a row without a partner
			}
			AddUnpaired(false,table,keyBNew);
			Pair(table,keyA??keyB,keyBNew);//a row of the start has the same key on both sides
		}

		public void AddUnpaired(bool isA,string table,string key) {
			(isA ? _hashSetNewA : _hashSetNewB).Add(key);
			_hashSetUnpaired.Add((isA ? "A " : "B ")+table+" "+key);
		}

		public bool IsUnpaired(bool isA,string table,string key) {
			return _hashSetUnpaired.Contains((isA ? "A " : "B ")+table+" "+key);
		}

		///<summary>Whether an earlier comparison, one that this one only builds on, left the row without a partner: its difference was judged there.</summary>
		public bool WasLeftAlone(bool isA,string table,string key) {
			return _keyPairsBefore!=null && !IsNew(isA,table,key) && (_keyPairsBefore.IsUnpaired(isA,table,key) || _keyPairsBefore.WasLeftAlone(isA,table,key));
		}

		///<summary>Whether the key was given to a row since the start, so it may be another one on the other side.</summary>
		public bool IsNew(bool isA,string table,string key) {
			return IsUnpaired(isA,table,key)
				|| (isA ? _dictAToB.TryGetValue(table,out Dictionary<string,string>? dictKeys) && dictKeys.ContainsKey(key) : _hashSetPairedB.Contains(table+" "+key));
		}

		///<summary>Whether an action made a row with this key, this one or one before.</summary>
		public bool IsKnown(bool isA,string table,string key) {
			return IsNew(isA,table,key) || (_keyPairsBefore!=null && _keyPairsBefore.IsKnown(isA,table,key));
		}

		public bool IsNewInAnyTable(bool isA,string key) {
			return (isA ? _hashSetNewA.Contains(key) : _hashSetNewB.Contains(key)) || (_keyPairsBefore!=null && _keyPairsBefore.IsNewInAnyTable(isA,key));
		}

		///<summary>The routed side's key of the same row: its partner, or the key itself for a row of the start. Null for a new row without a partner.</summary>
		public string? ToB(string table,string keyA) {
			if(IsUnpaired(true,table,keyA)) {
				return null;
			}
			if(_dictAToB.TryGetValue(table,out Dictionary<string,string>? dictKeys) && dictKeys.TryGetValue(keyA,out string? keyB)) {
				return keyB;
			}
			return _keyPairsBefore==null ? keyA : _keyPairsBefore.ToB(table,keyA);
		}

		///<summary>The partner that an earlier comparison, one that this one builds on, gave to a new row of the direct side; null for none.</summary>
		public string? FindPartnerBefore(string table,string keyA) {
			return _keyPairsBefore!=null && _keyPairsBefore.IsKnown(true,table,keyA) ? _keyPairsBefore.ToB(table,keyA) : null;
		}

		///<summary>The direct side's key of the same row, as ToB the other way.</summary>
		public string? ToA(string table,string keyB) {
			if(IsUnpaired(false,table,keyB)) {
				return null;
			}
			if(_hashSetPairedB.Contains(table+" "+keyB)) {
				return _dictAToB[table].FirstOrDefault(x => x.Value==keyB).Key;
			}
			return _keyPairsBefore==null ? keyB : _keyPairsBefore.ToA(table,keyB);
		}

		///<summary>The row that this difference leaves without a partner, and whose side it is on: one that only one side added, or the partner of one that only the other side deleted. Null
		///when there is none.</summary>
		public (bool IsA,string Key)? FindAlone(Difference difference) {
			bool isOfA=difference.KeyA!="";
			if(difference.Kind==DifferenceKind.Added) {
				return (isOfA,isOfA ? difference.KeyA : difference.KeyB);
			}
			if(difference.Kind!=DifferenceKind.Deleted) {
				return null;
			}
			string? keyPartner=isOfA ? ToB(difference.Table,difference.KeyA) : ToA(difference.Table,difference.KeyB);
			return keyPartner==null ? ((bool IsA,string Key)?)null : (!isOfA,keyPartner);
		}

		///<summary>Whether the difference is only that one side deleted a row which the other one no longer had, or never had: that was judged at an action before. The two sets have the
		///rows left alone, "table, tab, key".</summary>
		public static bool IsEndOfOneLeftAlone(Difference difference,ISet<string> setAloneA,ISet<string> setAloneB) {
			return difference.Kind==DifferenceKind.Deleted
				&& (difference.KeyA!="" ? setAloneA.Contains(difference.Table+"\t"+difference.KeyA) : setAloneB.Contains(difference.Table+"\t"+difference.KeyB));
		}

		///<summary>For the message about an unexpected difference: the tables in which the two values are one new row's keys.</summary>
		public List<string> FindTables(string? valueA,string? valueB) {
			List<string> listTables=new List<string>();
			if(valueA==null || valueB==null) {
				return listTables;
			}
			foreach(KeyValuePair<string,Dictionary<string,string>> pair in _dictAToB) {
				if(pair.Value.TryGetValue(valueA,out string? keyB) && keyB==valueB) {
					listTables.Add(pair.Key);
				}
			}
			return _keyPairsBefore==null ? listTables : listTables.Union(_keyPairsBefore.FindTables(valueA,valueB)).ToList();
		}

		public void AddTime(string timeA,string timeB) {
			_hashSetTimes.Add((timeA,timeB));
		}

		public bool IsSameTime(string? timeA,string? timeB) {
			return timeA!=null && timeB!=null && (_hashSetTimes.Contains((timeA,timeB)) || (_keyPairsBefore!=null && _keyPairsBefore.IsSameTime(timeA,timeB)));
		}

		///<summary>A random value (a GUID): the first time two are seen in the same place they are partners, and must be so everywhere.</summary>
		public bool IsSameRandom(string valueA,string valueB) {
			if(_dictRandomAToB.TryGetValue(valueA,out string? valuePartner)) {
				return valuePartner==valueB;
			}
			if(_dictRandomAToB.ContainsValue(valueB)) {
				return false;//two values of the direct side are one on the routed side
			}
			_dictRandomAToB[valueA]=valueB;
			return true;
		}
	}
}
