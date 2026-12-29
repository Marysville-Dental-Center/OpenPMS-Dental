// READS-G10: screens that the program does not read through the API yet, only for their times (docs/specs/api-reads.md, section 1.1): the program's own reading beside the one call that is to replace it.
// Nothing is compared: there is no code yet that makes the one from the other. When a screen is built, its line goes, and one with its fields takes its place.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.AppointmentsArea;

namespace ApiTrialTests.Reads {
	public static class TimeReads {
		public static IEnumerable<ReadTrial> Get() {
			yield return new ReadTrial("Time only: Account, a patient") { IsOnlyTimed=true,Operations=new[] { ApiOperations.GetAccountModule },Rights=new[] { EnumPermType.AccountModule },
				Cases=x => x.GetNums("SELECT PatNum FROM procedurelog WHERE ProcStatus=2 AND PatNum IN (SELECT PatNum FROM patient WHERE PatStatus=0) GROUP BY PatNum ORDER BY COUNT(*) DESC,PatNum LIMIT 3")
					.Select(patNum => new ReadCase("PatNum "+patNum,
						//As the module calls it: the aging runs after it shows, and the line of opening is not written
						() => AccountModules.GetAll(patNum,DateTime.MinValue,DateTime.MaxValue,false,true,true,true,false,PrefC.GetBool(PrefName.OrthoEnabled),isAgingDeferred:true)!=null,
						() => Ask(ApiOperations.GetAccountModule,new Dictionary<string,long> { ["PatNum"]=patNum }))) };
		}

		///<summary>True when it answered: the time is that of the call and of reading the JSON, without tables.</summary>
		private static object Ask(ApiOperation apiOperation,Dictionary<string,long> dictPath) {
			return AppointmentCalls.Send<JsonObject>(new ApiCall(apiOperation) { PathValues=dictPath }).Value!=null;
		}
	}
}
