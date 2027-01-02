// MA-ROUTE-2 (docs/specs/api-setup-lists-2.md, section 3.6): a prescription template with its alerts, as Edit Prescription Template changes them: row by row
// in the database as before, or, once the setup lists are routed, kept in memory and saved whole through the OpenPMS API (saveRxDef).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using DbRxAlert=OpenPmsDentalBusiness.RxAlert;
using DbRxDef=OpenPmsDentalBusiness.RxDef;

namespace OpenPmsDentalBusiness.Api.SetupLists {
	///<summary>One prescription template being edited. Routed (IsInMemory), nothing is stored before Save.</summary>
	public sealed class RxDefEdit {
		public static ApiWhole Whole { get; }=new ApiWhole(ApiOperations.GetRxDefWhole,ApiOperations.SaveRxDef,ApiOperations.DeleteRxDef,
			nameof(RxDefSave.RxDefNum),"prescription template");
		private readonly DbRxDef _rxDef;
		private readonly JsonObject? _jsonObjectOld;
		private readonly List<DbRxAlert> _listRxAlerts=new List<DbRxAlert>();
		private long _keyNew;
		public bool IsInMemory { get; }

		public RxDefEdit(DbRxDef rxDef) {
			_rxDef=rxDef;
			IsInMemory=SetupListsApi.IsOn();
			if(IsInMemory && rxDef.RxDefNum!=0) {
				_listRxAlerts=RxAlerts.Refresh(rxDef.RxDefNum);
				_jsonObjectOld=MakeBody();
			}
		}

		///<summary>A template through the API with its alerts as they were loaded, so without the database.</summary>
		public RxDefEdit(DbRxDef rxDef,List<DbRxAlert> listRxAlerts) {
			_rxDef=rxDef;
			IsInMemory=true;
			_listRxAlerts=listRxAlerts;
			_jsonObjectOld=rxDef.RxDefNum==0 ? null : MakeBody();
		}

		public List<DbRxAlert> GetAlerts() {
			return IsInMemory ? _listRxAlerts.ToList() : RxAlerts.Refresh(_rxDef.RxDefNum);
		}

		public void InsertAlert(DbRxAlert rxAlert) {
			if(!IsInMemory) {
				rxAlert.RxDefNum=_rxDef.RxDefNum;
				RxAlerts.Insert(rxAlert);
				return;
			}
			rxAlert.RxAlertNum=--_keyNew;
			_listRxAlerts.Add(rxAlert);
		}

		///<summary>In memory rxAlert is the list's own row, changed already.</summary>
		public void UpdateAlert(DbRxAlert rxAlert) {
			if(!IsInMemory) {
				RxAlerts.Update(rxAlert);
			}
		}

		public void DeleteAlert(DbRxAlert rxAlert) {
			if(!IsInMemory) {
				RxAlerts.Delete(rxAlert);
				return;
			}
			_listRxAlerts.Remove(rxAlert);
		}

		///<summary>Saves the template: the row alone when its alerts are stored already, else all of it.</summary>
		public void Save() {
			if(!ApiRouting.IsRouted(ApiArea.SetupLists)) {
				RxDefs.Update(_rxDef);
				return;
			}
			_rxDef.RxDefNum=SetupListsApi.SaveWhole(Whole,this,MakeBody(),_jsonObjectOld);
		}

		private JsonObject MakeBody() {
			return new JsonObject {
				[nameof(RxDefSave.RxDefNum)]=SetupListsApi.Key(_rxDef.RxDefNum),
				[nameof(RxDefSave.Drug)]=SetupListsApi.Text(_rxDef.Drug),
				[nameof(RxDefSave.Sig)]=SetupListsApi.Text(_rxDef.Sig),
				[nameof(RxDefSave.Disp)]=SetupListsApi.Text(_rxDef.Disp),
				[nameof(RxDefSave.Refills)]=SetupListsApi.Text(_rxDef.Refills),
				[nameof(RxDefSave.Notes)]=SetupListsApi.Text(_rxDef.Notes),
				[nameof(RxDefSave.IsControlled)]=_rxDef.IsControlled,
				[nameof(RxDefSave.RxCui)]=_rxDef.RxCui,
				[nameof(RxDefSave.IsProcRequired)]=_rxDef.IsProcRequired,
				[nameof(RxDefSave.PatientInstruction)]=SetupListsApi.Text(_rxDef.PatientInstruction),
				[nameof(RxDefSave.Alerts)]=SetupListsApi.Rows(_listRxAlerts,x => new JsonObject {
					[nameof(RxAlertSave.RxAlertNum)]=SetupListsApi.Key(x.RxAlertNum),
					[nameof(RxAlertSave.DiseaseDefNum)]=SetupListsApi.Key(x.DiseaseDefNum),
					[nameof(RxAlertSave.AllergyDefNum)]=SetupListsApi.Key(x.AllergyDefNum),
					[nameof(RxAlertSave.MedicationNum)]=SetupListsApi.Key(x.MedicationNum),
					[nameof(RxAlertSave.NotificationMsg)]=SetupListsApi.Text(x.NotificationMsg),
					[nameof(RxAlertSave.IsHighSignificance)]=x.IsHighSignificance,
				}),
			};
		}

		///<summary>mergeRxDefs: every other template's alerts move to the one kept, and the others are deleted; the API logs each.</summary>
		internal static void Merge(IEnumerable<long> enumerableRxDefNums,long rxDefNumInto) {
			SetupListsApi.GetSession().Send<ApiRxDef>(new ApiCall(ApiOperations.MergeRxDefs) {
				Body=new MergeRxDefsRequest { RxDefNumInto=rxDefNumInto,RxDefNumsFrom=enumerableRxDefNums.Where(x => x!=rxDefNumInto).Distinct().ToList(),
					ETags=Rows.ShownRecords.GetETags<OpenPmsDentalBusiness.RxDef>(ApiOperations.MergeRxDefs,"prescription",enumerableRxDefNums.Append(rxDefNumInto)) } });
		}
	}
}
