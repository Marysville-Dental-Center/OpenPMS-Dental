// READS-SETUP (docs/port-notes/READS-SETUP.md, section 11): the alert categories that a user has subscribed to, as Edit User shows and copies them, through the OpenPMS API.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using OpenPmsDentalBusiness.Api.Rows;
using OpenPmsDentalBusiness.Api.SetupLists;

namespace OpenPmsDentalBusiness.Api.TasksArea {
	public static class AlertSubReads {
		///<summary>Every page. ClinicNum -1: every clinic; 0: the headquarters. A user who is not stored yet has none.</summary>
		public static List<AlertSub> GetForUser(long userNum) {
			List<AlertSub> listAlertSubs=new List<AlertSub>();
			if(userNum==0) {
				return listAlertSubs;
			}
			AlertSubList alertSubList;
			do {
				List<KeyValuePair<string,string>> listQuery=new List<KeyValuePair<string,string>> { KeyValuePair.Create("UserNum",userNum.ToString(CultureInfo.InvariantCulture)) };
				if(listAlertSubs.Count>0) {
					listQuery.Add(KeyValuePair.Create("Offset",listAlertSubs.Count.ToString(CultureInfo.InvariantCulture)));
				}
				alertSubList=SetupListCalls.Send<AlertSubList>(new ApiCall(ApiOperations.ListAlertSubs) { Query=listQuery }).Value!;
				listAlertSubs.AddRange(alertSubList.Items.Select(ToRow));
			} while(alertSubList.Next!=null && alertSubList.Items.Count>0);
			return listAlertSubs.DistinctBy(x => x.AlertSubNum).ToList();
		}

		private static AlertSub ToRow(ApiAlertSub apiAlertSub) {
			string operationId=ApiOperations.ListAlertSubs.OperationId;
			return new AlertSub {
				AlertSubNum=apiAlertSub.AlertSubNum??throw ApiRowValues.MakeInvalidAnswer(operationId,nameof(ApiAlertSub.AlertSubNum)),
				UserNum=apiAlertSub.UserNum??0,ClinicNum=apiAlertSub.ClinicNum??0,AlertCategoryNum=apiAlertSub.AlertCategoryNum??0,
				Type=Enum.TryParse(apiAlertSub.Type,out AlertType alertType) ? alertType : AlertType.Generic,
			};
		}
	}
}
