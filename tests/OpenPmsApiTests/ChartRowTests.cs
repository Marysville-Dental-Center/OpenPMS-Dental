// READS-CHART (docs/port-notes/READS-CHART.md): one row of the Chart's progress notes from an answer of the OpenPMS API: its day and its time, also the odd ones of old rows. No database.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Clinical;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class ChartRowTests {
		private static ChartRow Make(string? time) {
			return new ChartRow(new ChartModuleRow { ObjectType="Commlog",ObjectNum=1,Date=new DateOnly(2026,10,30),Time=time },patNum:2);
		}

		///<summary>A procedure's time is a TIME column, which can hold more than a day and less than none. One such row stopped the whole Chart.</summary>
		[TestMethod]
		public void ATimeBeyondTheDay_IsTaken_AndTheDayStays() {
			foreach((string? time,TimeSpan expected) in new (string?,TimeSpan)[] { (null,TimeSpan.Zero),("9:05:00",new TimeSpan(9,5,0)),("23:59:59",new TimeSpan(23,59,59)),("26:00:00",TimeSpan.FromHours(26)),
				("-01:30:00",TimeSpan.FromMinutes(-90)),("838:59:59",new TimeSpan(838,59,59)) })
			{
				ChartRow chartRow=Make(time);
				Assert.AreEqual(expected,chartRow.Time,time);
				Assert.AreEqual(new DateTime(2026,10,30),chartRow.DateRow,time);
				Assert.AreEqual(new DateTime(2026,10,30)+expected,chartRow.DateTimeRow,time);
			}
		}

		[TestMethod]
		public void WhatIsNoTime_IsRefused() {
			foreach(string time in new[] { "9","09:60:00","09:00","1000:00:00","9:05:00\n","noon" }) {
				Assert.ThrowsExactly<ApiException>(() => Make(time),time);
			}
		}
	}
}
