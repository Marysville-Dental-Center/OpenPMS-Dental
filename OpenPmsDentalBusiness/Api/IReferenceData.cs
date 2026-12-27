// RD-1 (docs/specs/api-reads.md, sections 3.3 and 15.2): where the reading of the lists in memory (L1) and their use (L2: when a cache is filled, L4: when a list is asked for again) meet.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Collections.Generic;
using System.Threading;

namespace OpenPmsDentalBusiness.Api {
	///<summary>One answer of getReferenceData.</summary>
	public sealed class ReferenceDataAnswer {
		///<summary>Taken before the first list was read, so it holds for all of them.</summary>
		public ApiAsOf AsOf { get; }
		///<summary>One for each list asked for. Without rows: the version that was named still holds.</summary>
		public IReadOnlyList<ReferenceDataList> Lists { get; }

		public ReferenceDataAnswer(ApiAsOf asOf,IReadOnlyList<ReferenceDataList> lists) {
			AsOf=asOf;
			Lists=lists;
		}
	}

	///<summary>What the specification's table of lists (x-lists) says of a list, beside its columns.</summary>
	public sealed class ReferenceDataKind {
		public string Name { get; }
		///<summary>It depends on who asks.</summary>
		public bool IsPerUser { get; }
		///<summary>The types of events after which it may have changed, as they stand there: "site.*" is every type that begins so.</summary>
		public IReadOnlyList<string> Events { get; }
		///<summary>The names of rows that it is answered without (a preference that holds a credential): not known here, neither blank nor never set.</summary>
		public IReadOnlyList<string> WithoutRows { get; }

		public ReferenceDataKind(string name,bool isPerUser,IReadOnlyList<string> events,IReadOnlyList<string> withoutRows) {
			Name=name;
			IsPerUser=isPerUser;
			Events=events;
			WithoutRows=withoutRows;
		}
	}

	///<summary>getReferenceData and what its lists are to the program's caches. Nothing that is missing comes back empty: every method throws ApiException (invalid_answer) for a list or a field that an
	///answer lacks and the specification does not leave out.</summary>
	public interface IReferenceData {
		///<summary>Every list of the operation by its name, which is that of the program's class.</summary>
		IReadOnlyDictionary<string,ReferenceDataKind> Kinds { get; }

		///<summary>One call. dictVersions: the lists wanted, each with the version held, "" for none.</summary>
		ReferenceDataAnswer Read(IReadOnlyDictionary<string,string> dictVersions,bool isBackground,CancellationToken cancellationToken);

		///<summary>The list's rows as the cache keeps them, in the order of the answer.</summary>
		IReadOnlyList<TableBase> ToRows(ReferenceDataList referenceDataList);

		///<summary>Fills the caches of these lists, and makes those that are filled now and hold something of them anew. The preferences' cache is made of two lists, Prefs and PrefsOfJobs, always given
		///together. May ask for another cache's list, so the caller holds no lock.</summary>
		void Fill(IReadOnlyDictionary<string,IReadOnlyList<TableBase>> dictRows);
	}
}
