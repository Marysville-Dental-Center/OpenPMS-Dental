// READS-G10: the answer about the ERAs of some claims (getErasOfClaims), by the rules of the specification and with questions of its own to the database, not the program's.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using System.Linq;
using System.Text.Json.Nodes;
using MySqlConnector;
using OpenPmsDentalBusiness;

namespace ApiTrialTests.Reads {
	public sealed partial class ReadsStandIn {
		///<summary>Those that a claim is matched with; for a claim without any, those since its date of service that name its control number.</summary>
		private static JsonObject MakeErasOfClaims(MySqlConnection mySqlConnection,string body) {
			const string COLUMNS="SELECT etrans.EtransNum,etrans.DateTimeTrans,etrans.Note,etrans.CarrierNameRaw,etrans.TranSetId835";
			List<JsonObject> listItems=new List<JsonObject>();
			foreach(long claimNum in JsonNode.Parse(body)!["ClaimNums"]!.AsArray().Select(x => (long)x!)) {
				DataTable table=GetTable(mySqlConnection,COLUMNS+",MIN(etrans835attach.ClpSegmentIndex) AS ClpSegmentIndex FROM etrans835attach INNER JOIN etrans ON etrans.EtransNum=etrans835attach.EtransNum "
					+"WHERE etrans835attach.ClaimNum="+claimNum+" GROUP BY etrans.EtransNum ORDER BY etrans.DateTimeTrans DESC,etrans.EtransNum DESC");
				bool isMatched=table.Rows.Count>0;
				if(!isMatched) {
					table=GetTable(mySqlConnection,COLUMNS+",0 AS ClpSegmentIndex FROM claim INNER JOIN etrans ON etrans.Etype="+(int)EtransType.ERA_835+" AND etrans.DateTimeTrans>=claim.DateService "
						+"INNER JOIN etransmessagetext ON etransmessagetext.EtransMessageTextNum=etrans.EtransMessageTextNum "
						+"WHERE claim.ClaimNum="+claimNum+" AND claim.ClaimIdentifier!='' AND INSTR(etransmessagetext.MessageText,CONCAT('CLP*',claim.ClaimIdentifier,'*'))>0 ORDER BY etrans.DateTimeTrans DESC,etrans.EtransNum DESC");
				}
				listItems.AddRange(table.Rows.Cast<DataRow>().Select(x => new JsonObject { ["ClaimNum"]=claimNum,["EtransNum"]=ToNum(x["EtransNum"]),["ClpSegmentIndex"]=ToNum(x["ClpSegmentIndex"]),["IsMatched"]=isMatched,
					["DateTimeTrans"]=new DateTimeOffset((DateTime)x["DateTimeTrans"]).ToString("yyyy-MM-ddTHH:mm:sszzz",CultureInfo.InvariantCulture),["Note"]=x["Note"].ToString(),
					["PayerName"]=x["CarrierNameRaw"].ToString(),["TransactionSet"]=x["TranSetId835"].ToString()=="" ? null : x["TranSetId835"].ToString() }));
			}
			return new JsonObject { ["Items"]=ToArray(listItems) };
		}
	}
}
