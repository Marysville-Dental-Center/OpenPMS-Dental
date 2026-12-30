// READS-EHR, part 8 (docs/port-notes/READS-EHR.md): the measure events of all patients, by their kind and their days, read through the OpenPMS API.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using OpenPmsDentalBusiness.Api.Rows;

namespace OpenPmsDentalBusiness.Api.Clinical {
	///<summary>Each method throws ApiException when the API refuses or does not answer.</summary>
	internal static class EhrMeasureEventReads {
		///<summary>From one moment up to the other, both included, by kind, moment and patient. No kind: all of them.</summary>
		public static List<EhrMeasureEvent> Get(DateTime dateTimeStart,DateTime dateTimeEnd,EhrMeasureEventType? ehrMeasureEventType) {
			//The API takes days, both whole; the moments are compared here, as the database compares them.
			return ApiRows.List<EhrMeasureEvent>(new KindFilter { EventType=ehrMeasureEventType,DateStart=ToDay(dateTimeStart),DateEnd=ToDay(dateTimeEnd) })
				.Where(x => x.DateTEvent>=dateTimeStart && x.DateTEvent<=dateTimeEnd)
				.OrderBy(x => (int)x.EventType).ThenBy(x => x.DateTEvent).ThenBy(x => x.PatNum).ThenBy(x => x.EhrMeasureEventNum).ToList();
		}

		///<summary>Null when there is none of this kind.</summary>
		public static EhrMeasureEvent? GetNewest(EhrMeasureEventType ehrMeasureEventType) {
			return ApiRows.List<EhrMeasureEvent>(new KindFilter { EventType=ehrMeasureEventType }).OrderByDescending(x => x.DateTEvent).ThenByDescending(x => x.EhrMeasureEventNum).FirstOrDefault();
		}

		///<summary>Null, no limit, for the first and the last day there are.</summary>
		private static DateTime? ToDay(DateTime dateTime) {
			return dateTime.Year<1880 || dateTime.Year>=9999 ? (DateTime?)null : dateTime.Date;
		}

		///<summary>The generated filter of measure events leaves out what no index of the database serves. The list takes these too, and few are entered.</summary>
		private sealed class KindFilter:ApiRowFilter<EhrMeasureEvent> {
			public EhrMeasureEventType? EventType { get; set; }
			public DateTime? DateStart { get; set; }
			public DateTime? DateEnd { get; set; }

			public override void Fill(ApiRowQuery apiRowQuery) {
				apiRowQuery.Add(nameof(EventType),EventType,ApiRowTables._enumEhrMeasureEventType);
				apiRowQuery.Add(nameof(DateStart),DateStart,hasTime:false);
				apiRowQuery.Add(nameof(DateEnd),DateEnd,hasTime:false);
			}
		}
	}
}
