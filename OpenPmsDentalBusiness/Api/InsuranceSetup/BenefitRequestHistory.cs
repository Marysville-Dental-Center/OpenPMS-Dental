// READS-INS, piece 7 (docs/port-notes/READS-INS.md): the requests for benefits that were sent for a plan and a subscriber, as the plan's History lists them, from the OpenPMS API or from the database.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using OpenPmsDentalBusiness.Api.SetupLists;
using DbEtrans=OpenPmsDentalBusiness.Etrans;
using DbPatient=OpenPmsDentalBusiness.Patient;

namespace OpenPmsDentalBusiness.Api.InsuranceSetup {
	///<summary>One request.</summary>
	public sealed class BenefitRequestShown {
		///<summary>From the API only EtransNum, Etype, DateTimeTrans, Note and PatNum: a window that opens it reads it anew.</summary>
		public DbEtrans Request { get; }
		///<summary>Whom it was for: an old one names nobody and was for the subscriber.</summary>
		public string Name { get; }

		private BenefitRequestShown(DbEtrans etrans,string name) {
			Request=etrans;
			Name=name;
		}

		///<summary>The oldest first. Throws ApiException when they are read through the API and there is no answer.</summary>
		public static List<BenefitRequestShown> Read(long planNum,long insSubNum,long patNumSubscriber) {
			Meth.NoCheckMiddleTierRole();
			if(!ApiRouting.IsReadRouted(ApiArea.InsuranceSetup)) {
				List<DbEtrans> listEtranss=Etranss.GetList270ForPlan(planNum,insSubNum);
				DbPatient[] arrayPatients=Patients.GetMultPats(listEtranss.Select(x => x.PatNum).Append(patNumSubscriber).ToList());//Can contain 0.
				return listEtranss.Select(x => new BenefitRequestShown(x,Patients.GetOnePat(arrayPatients,x.PatNum==0 ? patNumSubscriber : x.PatNum).GetNameLFnoPref())).ToList();
			}
			ApiOperation apiOperation=ApiOperations.ListInsPlanBenefitRequests;
			InsPlanBenefitRequests insPlanBenefitRequests=SetupListCalls.Send<InsPlanBenefitRequests>(new ApiCall(apiOperation) { PathValues=new Dictionary<string,long> { ["PlanNum"]=planNum },
				Query=new[] { KeyValuePair.Create("InsSubNum",insSubNum.ToString(CultureInfo.InvariantCulture)) } }).Value!;
			return insPlanBenefitRequests.Items.Select(x => new BenefitRequestShown(new DbEtrans { EtransNum=x.EtransNum,Etype=SetupListCalls.ToEnum<EtransType>(x.Etype,apiOperation.OperationId,nameof(x.Etype)),
				DateTimeTrans=PracticeClock.FromApi(x.DateTimeTrans),Note=x.Note,PatNum=x.PatNum??0,PlanNum=planNum,InsSubNum=insSubNum },
				x.PatientName==null ? new DbPatient().GetNameLFnoPref() : Patients.GetNameLFnoPref(x.PatientName.LName,x.PatientName.FName,x.PatientName.MiddleI))).ToList();
		}
	}
}
