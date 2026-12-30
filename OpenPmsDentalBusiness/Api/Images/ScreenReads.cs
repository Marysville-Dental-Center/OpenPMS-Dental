// READS-SCHOOL (docs/port-notes/READS-SCHOOL.md): school screenings through the OpenPMS API: the groups of some days, a group's screenings and patients, and all that its window shows in one answer.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using OpenPmsDentalBusiness.Api.Rows;

namespace OpenPmsDentalBusiness.Api.ImagesArea {
	///<summary>What Edit Screening Group shows.</summary>
	public sealed class ScreenGroupWindowData {
		///<summary>The group as it is stored now; null from the database, where the window has it from the list.</summary>
		public ScreenGroup? Group;
		public List<ScreenPat> ListScreenPats=new List<ScreenPat>();
		public List<Screen> ListScreens=new List<Screen>();
		///<summary>By PatNum: last name first. A patient who is gone is not in it.</summary>
		public Dictionary<long,string> DictNames=new Dictionary<long,string>();
		///<summary>By ScreenNum: the patient of the screening's sheet. A screening without a sheet, or whose sheet is gone, is not in it.</summary>
		public Dictionary<long,long> DictSheetPatNums=new Dictionary<long,long>();
	}

	public static class ScreenReads {
		///<summary>ScreenGroups.GetForWindow (getScreenGroupEdit).</summary>
		public static ScreenGroupWindowData GetWindow(long screenGroupNum) {
			ApiOperation apiOperation=ApiOperations.GetScreenGroupEdit;
			JsonObject answer=ImagesCalls.Read<JsonObject>(apiOperation,ImagesCalls.Path("ScreenGroupNum",screenGroupNum)).Value!;
			ScreenGroupWindowData screenGroupWindowData=new ScreenGroupWindowData { Group=ImagesCalls.ToRow<ScreenGroup>(answer["Group"],apiOperation,"Group"),
				ListScreenPats=ImagesCalls.ToRows<ScreenPat>(answer["Patients"],apiOperation,"Patients"),ListScreens=ImagesCalls.ToRows<Screen>(answer["Screens"],apiOperation,"Screens") };
			for(int i=0;i<screenGroupWindowData.ListScreenPats.Count;i++) {
				JsonNode item=answer["Patients"]![i]!;
				long patNum=screenGroupWindowData.ListScreenPats[i].PatNum;
				if((bool?)item["Withheld"]==true) {
					screenGroupWindowData.DictNames[patNum]=Lans.g("FormScreenGroupEdit","(patient of another clinic)");
				}
				else if(item["Name"] is JsonObject name) {
					screenGroupWindowData.DictNames[patNum]=new Patient { LName=(string?)name["LName"]??"",FName=(string?)name["FName"]??"",Preferred=(string?)name["Preferred"]??"",
						MiddleI=(string?)name["MiddleI"]??"" }.GetNameLF();
				}
			}
			for(int i=0;i<screenGroupWindowData.ListScreens.Count;i++) {
				if((long?)answer["Screens"]![i]!["SheetPatNum"] is long patNumSheet) {
					screenGroupWindowData.DictSheetPatNums[screenGroupWindowData.ListScreens[i].ScreenNum]=patNumSheet;
				}
			}
			return screenGroupWindowData;
		}

		///<summary>ScreenGroups.Refresh: the last day counts whole.</summary>
		public static List<ScreenGroup> GetGroups(DateTime dateFrom,DateTime dateTo) {
			return ApiRows.List(new ScreenGroupFilter { DateFrom=dateFrom.Date,DateTo=dateTo.Date }).OrderBy(x => x.SGDate).ThenBy(x => x.ScreenGroupNum).ToList();
		}

		///<summary>Screens.GetScreensForGroup.</summary>
		public static List<Screen> GetScreens(long screenGroupNum) {
			return ApiRows.List(new ScreenFilter { ScreenGroupNum=screenGroupNum }).OrderBy(x => x.ScreenGroupOrder).ThenBy(x => x.ScreenNum).ToList();
		}

		///<summary>ScreenPats.GetForScreenGroup.</summary>
		public static List<ScreenPat> GetPatients(long screenGroupNum) {
			return ApiRows.List(new ScreenPatFilter { ScreenGroupNum=screenGroupNum }).OrderBy(x => x.ScreenPatNum).ToList();
		}
	}
}
