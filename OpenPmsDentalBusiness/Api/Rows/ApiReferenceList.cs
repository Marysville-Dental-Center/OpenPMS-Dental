// API-READS, L1 (docs/specs/api-reads.md, section 3.3): the lists that the program keeps in memory, as the specification's table of lists (x-lists) describes them. The descriptions are generated:
// Generated/ApiReferenceLists.g.cs.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;

namespace OpenPmsDentalBusiness.Api.Rows {
	///<summary>A list of getReferenceData. Immutable.</summary>
	public sealed class ApiReferenceList {
		///<summary>The list's name, which is that of the class with its cache (Providers).</summary>
		public string Name { get; }
		///<summary>The rows. What the list comes without stands in NotServed, beside what the API does not serve at all: in the program's rows such a column is not known (TableBase.GetIfKnown).</summary>
		public ApiRowTable Table { get; }
		///<summary>What the rows are ordered by, then by their key.</summary>
		public IReadOnlyList<string> Order { get; }
		///<summary>The names of rows that are left out, by PrefName or SettingKey.</summary>
		public IReadOnlyList<string> RowsLeftOut { get; }
		///<summary>The names of the only rows that the list has, or none when it has every row but those of RowsLeftOut.</summary>
		public IReadOnlyList<string> OnlyRows { get; }
		///<summary>The kinds of event after which the list may have changed ("provider.*").</summary>
		public IReadOnlyList<string> Events { get; }
		///<summary>Whether the rows depend on who is signed in.</summary>
		public bool IsPerUser { get; }

		public ApiReferenceList(string name,ApiRowTable apiRowTable,string[] arrayEvents,string[]? arrayOrder=null,string[]? arrayRowsLeftOut=null,string[]? arrayOnlyRows=null,bool isPerUser=false) {
			Name=name;
			Table=apiRowTable;
			Events=arrayEvents;
			Order=arrayOrder??Array.Empty<string>();
			RowsLeftOut=arrayRowsLeftOut??Array.Empty<string>();
			OnlyRows=arrayOnlyRows??Array.Empty<string>();
			IsPerUser=isPerUser;
		}

		public override string ToString() {
			return Name;
		}
	}

	public static partial class ApiReferenceLists {
		private static readonly Lazy<ApiReferenceList[]> _lazyAll=new Lazy<ApiReferenceList[]>(MakeAll);
		private static readonly Lazy<Dictionary<string,ApiReferenceList>> _lazyByName=new Lazy<Dictionary<string,ApiReferenceList>>(() => All.ToDictionary(x => x.Name,StringComparer.Ordinal));

		public static IReadOnlyList<ApiReferenceList> All => _lazyAll.Value;

		///<summary>Null for a list that this build does not know.</summary>
		public static ApiReferenceList? Find(string name) {
			return _lazyByName.Value.TryGetValue(name,out ApiReferenceList? apiReferenceList) ? apiReferenceList : null;
		}

		///<summary>Throws ArgumentException for a list that the specification does not have.</summary>
		public static ApiReferenceList Get(string name) {
			return Find(name)??throw new ArgumentException("The specification has no list "+name+" (x-lists of getReferenceData).",nameof(name));
		}
	}
}
