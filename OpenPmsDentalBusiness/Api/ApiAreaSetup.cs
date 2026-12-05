// Setup > OpenPMS API > Areas (docs/specs/maintenance-api.md, section 5; docs/specs/openpms-api-mode.md, section 3.1): what the window shows for
// each area of this build, when an area may be turned on, and the save. Package MAINT-API-1. No window and no network here, so it is tested
// on its own; the window reads the server's capabilities on a background thread and passes them in.
// Licensed under the GNU General Public License, version 2 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;

namespace OpenPmsDentalBusiness.Api {
	///<summary>One area as the window shows it.</summary>
	public sealed class ApiAreaRow {
		public ApiArea ApiArea { get; set; }
		///<summary>The area as a person reads it, capitalised: "Maintenance".</summary>
		public string AreaName { get; set; }="";
		///<summary>The office's switch as stored now.</summary>
		public bool IsOn { get; set; }
		///<summary>The switch as this workstation read it when it started; differs from IsOn until it restarts.</summary>
		public bool IsOnHere { get; set; }
		///<summary>Whether the server serves every operation of the area; null when its capabilities could not be read.</summary>
		public bool? IsServed { get; set; }
	}

	public static class ApiAreaSetup {
		public const string LOG_PREFIX="OpenPMS API area switch";

		///<summary>One row per area of this build, in the enum's order. apiAreaSwitchesStored: as stored now; apiAreaSwitchesHere: as read at this
		///workstation's start; listAreasServed: null when the server's capabilities could not be read.</summary>
		public static List<ApiAreaRow> GetRows(ApiAreaSwitches apiAreaSwitchesStored,ApiAreaSwitches apiAreaSwitchesHere,List<ApiArea>? listAreasServed) {
			return ApiRouting.AreasInThisBuild.Select(x => new ApiAreaRow {
				ApiArea=x,
				AreaName=GetAreaName(x),
				IsOn=apiAreaSwitchesStored.IsOn(x),
				IsOnHere=apiAreaSwitchesHere.IsOn(x),
				IsServed=listAreasServed?.Contains(x),
			}).ToList();
		}

		public static string GetAreaName(ApiArea apiArea) {
			string areaText=ApiRouting.GetAreaText(apiArea);
			return areaText=="" ? "" : char.ToUpperInvariant(areaText[0])+areaText.Substring(1);
		}

		public static string GetServedText(ApiAreaRow apiAreaRow) {
			if(apiAreaRow.IsServed==null) {
				return "Unknown: the OpenPMS API did not answer";
			}
			return apiAreaRow.IsServed.Value ? "Yes" : "No";
		}

		public static string GetSwitchText(ApiAreaRow apiAreaRow) {
			string text=apiAreaRow.IsOn ? "On" : "Off";
			if(apiAreaRow.IsOn!=apiAreaRow.IsOnHere) {
				text+=" (here after a restart)";
			}
			return text;
		}

		///<summary>Why the area cannot be turned on now, or "" when it can: only while the server serves it (3.1), so no workstation finds it
		///unavailable the moment it restarts.</summary>
		public static string GetTurnOnProblem(ApiAreaRow apiAreaRow) {
			if(apiAreaRow.IsOn) {
				return apiAreaRow.AreaName+" already uses the OpenPMS API.";
			}
			if(apiAreaRow.IsServed==null) {
				return "The OpenPMS API did not answer, so it cannot be checked that it serves "+ApiRouting.GetAreaText(apiAreaRow.ApiArea)
					+". Try again when it answers.";
			}
			if(!apiAreaRow.IsServed.Value) {
				return "The OpenPMS API does not serve "+ApiRouting.GetAreaText(apiAreaRow.ApiArea)+" in a version this program can use. Update the "
					+"OpenPMS API first.";
			}
			return "";
		}

		///<summary>The question asked before an area is turned on.</summary>
		public static string GetTurnOnQuestion(ApiAreaRow apiAreaRow) {
			return "Turn on "+ApiRouting.GetAreaText(apiAreaRow.ApiArea)+" through the OpenPMS API?\r\n\r\n"
				+"Every workstation must run this release or later: an older release does not know this switch and would keep writing "
				+ApiRouting.GetAreaText(apiAreaRow.ApiArea)+" straight to the database.\r\n\r\n"
				+"Each workstation uses the API for it once the program restarts there. While the API is not answering, "
				+ApiRouting.GetAreaText(apiAreaRow.ApiArea)+" cannot be used.";
		}

		///<summary>The question asked before an area is turned off.</summary>
		public static string GetTurnOffQuestion(ApiAreaRow apiAreaRow) {
			return "Turn off "+ApiRouting.GetAreaText(apiAreaRow.ApiArea)+" through the OpenPMS API?\r\n\r\n"
				+"Each workstation goes back to the database for it once the program restarts there; until then it keeps using the API.";
		}

		///<summary>The office's switches as stored now (not the cache read at start-up).</summary>
		public static ApiAreaSwitches ReadStored() {
			List<string> listKeys=ApiRouting.AreasInThisBuild.Select(ApiAreaSwitches.GetSettingKey).ToList();
			return ApiAreaSwitches.FromSettings(ForkSettings.GetValues(listKeys));
		}

		///<summary>Saves an area's switch, under Security Admin (checked by ForkSettings.Save, with its security-log entry and the signal to the
		///other workstations). Throws ApplicationException when the user lacks Security Admin.</summary>
		public static void Save(ApiArea apiArea,bool isOn) {
			ForkSetting forkSetting=new ForkSetting { SettingKey=ApiAreaSwitches.GetSettingKey(apiArea),
				SettingValue=isOn ? ApiAreaSwitches.VALUE_ON : ApiAreaSwitches.VALUE_OFF };
			ForkSettings.Save(new List<ForkSetting> { forkSetting },EnumPermType.SecurityAdmin,LOG_PREFIX);
		}
	}
}
