// MA-ROUTE-CHART (docs/specs/api-chart-clinical.md, 3.9 and 4.13): the saves of the EHR's setup that are more than one row: who sees which decision support, and the
// practice's object identifiers. The other tables are plain rows (HealthSaves.SaveRow, Rows.ApiRows) and one list (HIE).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using OpenPmsDentalBusiness.Api.Rows;

namespace OpenPmsDentalBusiness.Api.Clinical {
	public static class EhrSetupSaves {
		///<summary>The permissions that differ from those the window opened with (the same users at the same places). The API makes the row of a user who has none. Nothing is compared: each is yes or no, so
		///whoever changed the same one here and elsewhere made it the same.</summary>
		public static void SaveCdsPermissions(List<CDSPermission> listCDSPermissions,List<CDSPermission> listCDSPermissionsOld) {
			SaveCdsPermissionsRequest saveCdsPermissionsRequest=new SaveCdsPermissionsRequest();
			foreach((CDSPermission permission,CDSPermission permissionOld) in listCDSPermissions.Zip(listCDSPermissionsOld).Where(x => x.First.UserNum==x.Second.UserNum)) {
				bool? ToSend(Func<CDSPermission,bool> funcGet) {
					return funcGet(permission)==funcGet(permissionOld) ? (bool?)null : funcGet(permission);
				}
				SaveCdsPermissionsRequestItemsItem item=new SaveCdsPermissionsRequestItemsItem { UserNum=permission.UserNum,SetupCDS=ToSend(x => x.SetupCDS),ShowCDS=ToSend(x => x.ShowCDS),
					ShowInfobutton=ToSend(x => x.ShowInfobutton),EditBibliography=ToSend(x => x.EditBibliography),ProblemCDS=ToSend(x => x.ProblemCDS),
					MedicationCDS=ToSend(x => x.MedicationCDS),AllergyCDS=ToSend(x => x.AllergyCDS),DemographicCDS=ToSend(x => x.DemographicCDS),
					LabTestCDS=ToSend(x => x.LabTestCDS),VitalCDS=ToSend(x => x.VitalCDS) };
				if(new[] { item.SetupCDS,item.ShowCDS,item.ShowInfobutton,item.EditBibliography,item.ProblemCDS,item.MedicationCDS,item.AllergyCDS,item.DemographicCDS,
					item.LabTestCDS,item.VitalCDS }.Any(x => x!=null))
				{
					saveCdsPermissionsRequest.Items.Add(item);
				}
			}
			ClinicalCalls.IsRouted();//throws when the API cannot be used
			if(saveCdsPermissionsRequest.Items.Count>0) {
				ClinicalCalls.Save<CdsPermissionRows>(listCDSPermissions,ApiOperations.SaveCdsPermissions,saveCdsPermissionsRequest);
			}
		}

		///<summary>The identifiers that differ from those the window opened with. The API makes the row of a kind that has none. funcReadStored: as they are stored now; ApiFieldsChangedException when
		///somebody else changed the same one. After "Yes" listOIDInternalsOld has theirs.</summary>
		public static void SaveOids(List<OIDInternal> listOIDInternals,List<OIDInternal> listOIDInternalsOld,Func<List<OIDInternal>> funcReadStored) {
			ClinicalCalls.IsRouted();
			JsonObject ToBody(List<OIDInternal> list) {
				JsonObject jsonObject=new JsonObject();
				foreach(OIDInternal oIDInternal in list) {
					jsonObject[oIDInternal.IDType.ToString()]=oIDInternal.IDRoot??"";
				}
				return jsonObject;
			}
			JsonObject stored=new JsonObject();
			ChangedWhole.Save(ApiOperations.SaveOidInternals,"identifiers",ToBody(listOIDInternals),ToBody(listOIDInternalsOld),() => stored=ToBody(funcReadStored()),
				body => ClinicalCalls.Save<OidInternalRows>(listOIDInternals,ApiOperations.SaveOidInternals,new SaveOidInternalsRequest {
					Items=body.Where(x => !ChangedFields.IsSame(x.Value,stored[x.Key])).Select(x => new SaveOidInternalsRequestItemsItem { IDType=x.Key,IDRoot=(string?)x.Value??"" }).ToList() }),
				(name,value) => listOIDInternalsOld.FindAll(x => x.IDType.ToString()==name).ForEach(x => x.IDRoot=(string?)value??""));
		}
	}
}
