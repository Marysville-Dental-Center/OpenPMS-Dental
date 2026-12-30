// READS-TP (docs/port-notes/READS-TP.md, "The buttons"): the fee of a new procedure that is shown before it is stored (Add in the Chart and in Edit Appointment, which open Edit Procedure), from the OpenPMS API, so that
// nobody reads the coverage and the fees for it. A procedure that is stored at once needs none: createProcedures fills it in (ProcedureSaves.IsLeftToApi).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using DbProcedure=OpenPmsDentalBusiness.Procedure;

namespace OpenPmsDentalBusiness.Api.Procs {
	public static class ProcedureFees {
		///<summary>The fee of the procedure, which has its patient, code, provider, clinic, status and dates already: that of its day for a completed one, of today for the others. Waits. Throws ApiException.</summary>
		public static double Lookup(DbProcedure procedure) {
			List<KeyValuePair<string,string>> listQuery=new List<KeyValuePair<string,string>>();
			void Add(string name,long num) {
				if(num>0) {
					listQuery.Add(new KeyValuePair<string,string>(name,num.ToString(CultureInfo.InvariantCulture)));
				}
			}
			Add(nameof(DbProcedure.CodeNum),procedure.CodeNum);
			Add(nameof(DbProcedure.PatNum),procedure.PatNum);
			Add(nameof(DbProcedure.ProvNum),procedure.ProvNum);
			Add(nameof(DbProcedure.ClinicNum),procedure.ClinicNum);
			DateTime dateAsOf=Fees.GetDateAsOfForProc(procedure);
			if(dateAsOf!=DateTime.Today) {//else the API takes its own day
				listQuery.Add(new KeyValuePair<string,string>("AsOf",ProcedureSaves.ToDate(dateAsOf)));
			}
			//A plan can exclude a code for some teeth only: ToothNum and ToothRange are asked with as soon as the operation takes them.
			return (double)ProcedureCalls.GetSession().Send<FeeLookupResult>(new ApiCall(ApiOperations.LookupFee) { Query=listQuery }).Value!.Amount;
		}
	}
}
