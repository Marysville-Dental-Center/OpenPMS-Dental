// PLAIN-READS (docs/port-notes/PLAIN-READS.md, "Sheets that show an image"): rows of sheets through the OpenPMS API (listSheets), for the questions that need no more than which sheets there are: those
// that show an image or a mount, and a patient's of one day. One place for all who say the dates of the sheets when an image cannot be deleted.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using OpenPmsDentalBusiness.Api.Rows;
using DbDocument=OpenPmsDentalBusiness.Document;
using DbSheet=OpenPmsDentalBusiness.Sheet;

namespace OpenPmsDentalBusiness.Api.ImagesArea {
	public static class SheetRows {
		public static bool IsOn() {
			return ApiRouting.IsReadRouted(ApiArea.Images);
		}

		///<summary>Sheets.GetForDocument: in an image field, or as the document of a referral letter. Deleted sheets are none. Throws ApiException.</summary>
		public static List<DbSheet> GetForDocument(long docNum) {
			return docNum<=0 ? new List<DbSheet>() : List(new SheetFilter { ImageDocNum=docNum });
		}

		///<summary>Sheets.GetForMount. Throws ApiException.</summary>
		public static List<DbSheet> GetForMount(long mountNum) {
			return mountNum<=0 ? new List<DbSheet>() : List(new SheetFilter { ImageMountNum=mountNum });
		}

		///<summary>Sheets.GetForPatientForToday: of the server's today. Throws ApiException.</summary>
		public static List<DbSheet> GetForPatientForToday(long patNum) {
			DateTime dateToday=PracticeClock.GetNow().Date;
			return patNum<=0 ? new List<DbSheet>() : List(new SheetFilter { PatNum=patNum }).FindAll(x => x.DateTimeSheet.Date==dateToday);
		}

		private static List<DbSheet> List(SheetFilter sheetFilter) {
			return ApiRows.List(sheetFilter).FindAll(x => !x.IsDeleted).OrderBy(x => x.SheetNum).ToList();
		}

		#region The dates, after a refusal
		///<summary>The dates of the sheets that show the image, or else the other one of its pair. Empty when none does any more. Through the API also when they cannot be read, for example without a right
		///for sheets: the refusal is then said in the API's own words.</summary>
		public static List<DateTime> GetDates(DbDocument document) {
			if(!IsOn()) {
				return new[] { document }.Concat(DocumentPairs.GetPartners(new[] { document })).Select(x => GetDates(Sheets.GetForDocument(x.DocNum))).FirstOrDefault(x => x.Count>0)??new List<DateTime>();
			}
			return ReadOrNone(() => {
				List<DateTime> listDates=GetDates(GetForDocument(document.DocNum));
				if(listDates.Count>0) {
					return listDates;
				}
				foreach(ApiDocumentPair apiDocumentPair in ImagesCalls.Read<DocumentPairList>(ApiOperations.ListDocumentPairs,null,("DocNums",document.DocNum.ToString(CultureInfo.InvariantCulture))).Value!.Items) {
					long docNumOther=(apiDocumentPair.DocNumOriginal==document.DocNum ? apiDocumentPair.DocNumDisplay : apiDocumentPair.DocNumOriginal)??0;
					listDates=GetDates(GetForDocument(docNumOther).FindAll(x => x.PatNum==document.PatNum));//a pair is of one patient; one that is not is broken
					if(listDates.Count>0) {
						return listDates;
					}
				}
				return listDates;
			});
		}

		///<summary>The same for a mount.</summary>
		public static List<DateTime> GetDatesOfMount(long mountNum) {
			return IsOn() ? ReadOrNone(() => GetDates(GetForMount(mountNum))) : GetDates(Sheets.GetForMount(mountNum));
		}

		private static List<DateTime> GetDates(List<DbSheet> listSheets) {
			return listSheets.Select(x => x.DateTimeSheet).ToList();
		}

		private static List<DateTime> ReadOrNone(Func<List<DateTime>> func) {
			try {
				return func();
			}
			catch(ApiException ex) {
				ApiLog.Write("PLAIN-READS: the dates of the sheets were not read: "+ex.ToLogLine());
				return new List<DateTime>();
			}
		}
		#endregion The dates, after a refusal
	}
}
