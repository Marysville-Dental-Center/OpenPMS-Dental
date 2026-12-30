// READS-TASKS, piece B1 (docs/port-notes/READS-TASKS.md, part 6): the records that the texts of tasks and notes name, as the answer's References name them. Nothing is read for a name: one that the
// answer does not have leaves the stored words.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;

namespace OpenPmsDentalBusiness.Api.TasksArea {
	public static class TaskReferenceNames {
		///<summary>For the texts of one answer. A new one for each answer, as it keeps its names.</summary>
		public static StoredTextNamer Create(IEnumerable<ApiRecordReference>? references,bool isShowingPaymentNums) {
			RecordNameBook recordNameBook=GetBook(references);
			return new StoredTextNamer(x => recordNameBook) { IsShowingPaymentNums=isShowingPaymentNums };
		}

		///<summary>A kind that the program does not know, and a name that is no name (GetApiName), are left out. Withheld: by its kind alone, which leaves the stored words.</summary>
		public static RecordNameBook GetBook(IEnumerable<ApiRecordReference>? references) {
			RecordNameBook recordNameBook=new RecordNameBook();
			foreach(ApiRecordReference apiRecordReference in (references??Enumerable.Empty<ApiRecordReference>()).Where(x => x!=null && x.Num>0)) {
				if(!RecordNames.TryGetKindOfApi(apiRecordReference.Kind,out RecordKind recordKind)) {
					continue;
				}
				bool isWithheld=apiRecordReference.Withheld==true;
				RecordName? recordName=RecordNames.GetFromApi(new RecordReference(recordKind,apiRecordReference.Num,"",isWithheld ? null : RecordNameText.GetApiName(apiRecordReference.Name),isWithheld,
					RecordNameText.GetApiName(apiRecordReference.Short),RecordNameText.GetApiName(apiRecordReference.Subject),Math.Max(0,apiRecordReference.PatNum??0),apiRecordReference.IsGone==true));
				if(recordName!=null && (isWithheld || recordNameBook.Get(recordKind,apiRecordReference.Num)==null)) {//withheld wins
					recordNameBook.Add(recordName);
				}
			}
			return recordNameBook;
		}
	}
}
