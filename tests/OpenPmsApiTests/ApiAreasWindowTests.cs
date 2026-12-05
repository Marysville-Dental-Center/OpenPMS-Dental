// MAINT-API-1: Setup > OpenPMS API > Areas (docs/specs/maintenance-api.md, section 5): the rows and texts (ApiAreaSetup), when an area may be
// turned on, the window's layout audit in each state, and its gallery at 100% and 150% (opt-in, OPMS_MAINT_API_GALLERY; a connected desktop).
// Licensed under the GNU General Public License, version 2 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness.Api;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class ApiAreasWindowTests {
		private static ApiAreaSwitches Switches(bool isMaintenanceOn) {
			return ApiAreaSwitches.FromSettings(isMaintenanceOn ? new[] { new KeyValuePair<string,string>("ApiAreaRoutedMaintenance","1") }
				: Array.Empty<KeyValuePair<string,string>>());
		}

		private static ApiAreaRow Row(string state) {
			switch(state) {
				case "served-off":
					return ApiAreaSetup.GetRows(Switches(false),Switches(false),new List<ApiArea> { ApiArea.Maintenance }).Single();
				case "on-after-restart":
					return ApiAreaSetup.GetRows(Switches(true),Switches(false),new List<ApiArea> { ApiArea.Maintenance }).Single();
				case "not-served":
					return ApiAreaSetup.GetRows(Switches(false),Switches(false),new List<ApiArea>()).Single();
				case "not-answering":
					return ApiAreaSetup.GetRows(Switches(true),Switches(true),null).Single();
			}
			throw new ArgumentException(state);
		}

		private static readonly string[] _arrayStates={ "served-off","on-after-restart","not-served","not-answering" };

		[TestMethod]
		public void Rows_OnePerAreaOfThisBuild_WithTheirTexts() {
			ApiAreaRow apiAreaRow=Row("served-off");
			Assert.AreEqual("Maintenance",apiAreaRow.AreaName);
			Assert.AreEqual("Yes",ApiAreaSetup.GetServedText(apiAreaRow));
			Assert.AreEqual("Off",ApiAreaSetup.GetSwitchText(apiAreaRow));
			Assert.AreEqual("On (here after a restart)",ApiAreaSetup.GetSwitchText(Row("on-after-restart")));
			Assert.AreEqual("No",ApiAreaSetup.GetServedText(Row("not-served")));
			Assert.AreEqual("Unknown: the OpenPMS API did not answer",ApiAreaSetup.GetServedText(Row("not-answering")));
			Assert.AreEqual("On",ApiAreaSetup.GetSwitchText(Row("not-answering")));
		}

		[TestMethod]
		public void TurnOn_OnlyWhileServed_AndTheQuestionWarnsOfOlderReleases() {
			Assert.AreEqual("",ApiAreaSetup.GetTurnOnProblem(Row("served-off")));
			StringAssert.Contains(ApiAreaSetup.GetTurnOnProblem(Row("not-served")),"does not serve maintenance");
			StringAssert.Contains(ApiAreaSetup.GetTurnOnProblem(Row("not-answering")),"already uses");
			ApiAreaRow apiAreaRowUnknown=ApiAreaSetup.GetRows(Switches(false),Switches(false),null).Single();
			StringAssert.Contains(ApiAreaSetup.GetTurnOnProblem(apiAreaRowUnknown),"did not answer");
			string question=ApiAreaSetup.GetTurnOnQuestion(Row("served-off"));
			StringAssert.Contains(question,"Every workstation must run this release or later");
			StringAssert.Contains(question,"once the program restarts there");
			StringAssert.Contains(ApiAreaSetup.GetTurnOffQuestion(Row("on-after-restart")),"goes back to the database");
			Assert.AreEqual("ApiAreaRoutedMaintenance",ApiAreaSwitches.GetSettingKey(ApiArea.Maintenance),"The key ApiConnection reads at start-up.");
		}

		private static FrmApiAreas CreateWindow(string state) {
			FrmApiAreas frmApiAreas=new FrmApiAreas(new ApiAreasWindowData());
			WpfGalleryKit.RaiseLoad(frmApiAreas);
			frmApiAreas.ShowRows(new List<ApiAreaRow> { Row(state) });
			return frmApiAreas;
		}

		[TestMethod]
		public void LayoutAudit_EveryState_ControlsInside_NoOverlap_NoTextCut() {
			List<string> listProblems=new List<string>();
			WpfGalleryKit.RunSta(() => {
				foreach(string state in _arrayStates) {
					listProblems.AddRange(WpfGalleryKit.Audit(CreateWindow(state)).Select(x => state+": "+x));
				}
			});
			if(listProblems.Count>0) {
				Assert.Fail(listProblems.Count+" layout problem(s): "+string.Join(" | ",listProblems));
			}
		}

		[TestMethod]
		public void Gallery_ApiAreas_At100And150() {
			string? folder=Environment.GetEnvironmentVariable("OPMS_MAINT_API_GALLERY");
			if(string.IsNullOrEmpty(folder)) {
				Assert.Inconclusive("Opt-in: OPMS_MAINT_API_GALLERY names the folder for the OpenPMS API Areas pictures.");
			}
			Directory.CreateDirectory(folder!);
			WpfGalleryKit.RunSta(() => {
				if(!WpfGalleryKit.RendersWpf()) {
					Assert.Inconclusive("WPF does not draw in this session (a disconnected or locked desktop).");
				}
				foreach(string state in _arrayStates) {
					foreach(float scale in new[] { 1f,1.5f }) {
						WpfGalleryKit.Render(CreateWindow(state),Path.Combine(folder!,"api-areas-"+state+"-"+(int)Math.Round(scale*100)+".png"),scale);
					}
				}
			});
		}
	}
}
