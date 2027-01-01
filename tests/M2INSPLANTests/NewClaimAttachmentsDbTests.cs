// SILENT-READS (docs/port-notes/SILENT-READS.md): new claims whose procedures' attachments could not be read from the OpenPMS API, through ClaimL on the scratch database: the claims are made, and it
// is said once for all of them, by the Account's ways to a claim before Edit Claim opens and never by one that is not verbose (Procedures Not Billed says it once for its batch). Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;
using BPROCTests;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsApi.Tests;
using OpenPmsDental;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Clearinghouse;
using OpenPmsDentalBusiness.Eclaims;
using static M2INSPLANTests.InsTestData;
using Claim=OpenPmsDentalBusiness.Claim;
using ClaimProc=OpenPmsDentalBusiness.ClaimProc;

namespace M2INSPLANTests {
	[TestClass]
	public class NewClaimAttachmentsDbTests {
		private const string ONE="The claim is made, but attachments that the provider chose for its procedures could not be read and are not on it.";
		private const string ADD="Add them in Edit Claim.";
		private long _clearinghouseDefaultOld;
		private Func<ApiArea,bool>? _funcIsRoutedOld;

		[TestInitialize]
		public void TestInitialize() {
			InsPlanDb.Begin();
			_clearinghouseDefaultOld=PrefC.GetLong(PrefName.ClearinghouseDefaultDent);
			_funcIsRoutedOld=ApiRouting.FuncIsRoutedOverride;
			ApiRouting.FuncIsRoutedOverride=apiArea => false;//the program makes the claim, as while Legacy Open Dental claims is on
			Prefs.UpdateLong(PrefName.ClearinghouseDefaultDent,1);
			Cache.Refresh(InvalidType.Prefs);
			SetAddress(ApiAddress.Parse("api.example.com"));//set up; the test's user can't sign in to it, so nothing is sent and nothing is read
		}

		[TestCleanup]
		public void TestCleanup() {
			SetAddress(null);
			ApiRouting.FuncIsRoutedOverride=_funcIsRoutedOld;
			if(InsPlanDb.SkipReason==null) {
				Prefs.UpdateLong(PrefName.ClearinghouseDefaultDent,_clearinghouseDefaultOld);
				Cache.Refresh(InvalidType.Prefs);
			}
		}

		private static void SetAddress(ApiAddress? apiAddress) {
			const BindingFlags FLAGS=BindingFlags.Static|BindingFlags.NonPublic;
			typeof(ApiConnection).GetField("_apiAddress",FLAGS)!.SetValue(null,apiAddress);
			typeof(ApiConnection).GetField("_isAddressRead",FLAGS)!.SetValue(null,true);
		}

		///<summary>A patient with one completed procedure, covered by a dental plan and, asked for, a second one.</summary>
		private static (Patient patient,Procedure procedure) NewCase(bool hasSecondary) {
			Covered covered=Cover(NewPlan().PlanNum);
			if(hasSecondary) {
				InsSub insSub=new InsSub { PlanNum=NewPlan().PlanNum,Subscriber=covered.Patient.PatNum,SubscriberID="SUB"+Next(),BenefitNotes="",SubscNote="",ReleaseInfo=true,AssignBen=true };
				InsSubs.Insert(insSub);
				PatPlans.Insert(new PatPlan { PatNum=covered.Patient.PatNum,InsSubNum=insSub.InsSubNum,PatID="",Relationship=Relat.Self,Ordinal=2 });
			}
			Procedure procedure=new Procedure { PatNum=covered.Patient.PatNum,CodeNum=ProcedureCodes.GetFirstOrDefault(x => x.ProcCode=="D2740").CodeNum,ProcStatus=ProcStat.C,ProcFee=100,
				ProcDate=DateTime.Today,ToothNum="3",ProvNum=Providers.GetFirstOrDefault(x => true).ProvNum,Surf="",ToothRange="",MedicalCode="",DiagnosticCode="" };
			Procedures.Insert(procedure);
			Family family=Patients.GetFamily(covered.Patient.PatNum);
			List<InsSub> listInsSubs=InsSubs.RefreshForFam(family);
			List<InsPlan> listInsPlans=InsPlans.RefreshForSubList(listInsSubs);
			List<PatPlan> listPatPlans=PatPlans.Refresh(covered.Patient.PatNum);
			Procedures.ComputeEstimates(procedure,covered.Patient.PatNum,new List<ClaimProc>(),true,listInsPlans,listPatPlans,Benefits.Refresh(listPatPlans,listInsSubs),30,listInsSubs);
			return (Patients.GetPat(covered.Patient.PatNum),procedure);
		}

		private static CreateClaimDataWrapper GetWrapper(Patient patient,Procedure procedure) {
			CreateClaimDataWrapper createClaimDataWrapper=ClaimL.GetCreateClaimDataWrapper(patient,Patients.GetFamily(patient.PatNum),
				new List<CreateClaimItem> { new CreateClaimItem { ProcNum=procedure.ProcNum,ChargesDouble=100,IsSelected=true } },true);
			Assert.IsFalse(createClaimDataWrapper.HasError,createClaimDataWrapper.ErrorMessage);
			return createClaimDataWrapper;
		}

		///<summary>New Claim in the Account: the primary, and after its Edit Claim the secondary. One box, before Edit Claim opens, for both.</summary>
		[TestMethod]
		public void NewClaim_PrimaryAndSecondary_SaidOnceBeforeEditClaim() {
			(Patient patient,Procedure procedure)=NewCase(hasSecondary:true);
			List<string> listOpened=new List<string>();
			CreateClaimDataWrapper? createClaimDataWrapper=null;
			List<string> listMessages=WindowRig.Run(() => createClaimDataWrapper=ClaimL.CreateClaimFromWrapper(true,GetWrapper(patient,procedure)),form => {
				listOpened.Add(form.GetType().Name);
				if(!(form is FormClaimEdit)) {
					return false;
				}
				form.BeginInvoke(() => form.DialogResult=DialogResult.OK);//saved, as OK ends it; what it saves is not the matter here
				return true;
			});
			Assert.AreEqual(2,Claims.Refresh(patient.PatNum).Count,"Both claims are made. "+string.Join(" | ",listMessages));
			Assert.AreEqual(2,createClaimDataWrapper!.CountClaimsAttachmentsNotRead);
			string message=listMessages.Single(x => x.Contains("could not be read"));
			StringAssert.Contains(message,ONE+" The claims for the patient's other insurance, made next, may be without them too. "+ADD);
			Assert.IsTrue(listMessages.IndexOf(message)<listOpened.IndexOf(nameof(FormClaimEdit)),"Said before Edit Claim opens, where they are added: "+string.Join(" | ",listMessages));
		}

		///<summary>Primary in the Account's menu: said when the claim is made, before Edit Claim opens on it.</summary>
		[TestMethod]
		public void MenuPrimary_SaidOnceBeforeEditClaim() {
			(Patient patient,Procedure procedure)=NewCase(hasSecondary:true);
			List<string> listOpened=new List<string>();
			List<string> listMessages=WindowRig.Run(() => {
				CreateClaimDataWrapper createClaimDataWrapper=GetWrapper(patient,procedure);
				Claim claim=ClaimL.CreateClaim(new Claim { ClaimStatus="W",DateSent=DateTime.Today },"P",true,createClaimDataWrapper);
				Assert.AreNotEqual(0,claim.ClaimNum,"The claim is made.");
				ClaimL.EditNewClaims(claim,createClaimDataWrapper,0);
			},form => {
				listOpened.Add(form.GetType().Name);
				if(form is FormClaimEdit) {
					form.BeginInvoke(() => form.DialogResult=DialogResult.OK);
					return true;
				}
				return false;
			});
			string message=listMessages.Single(x => x.Contains("could not be read"));
			StringAssert.Contains(message,ONE+" "+ADD);
			Assert.IsTrue(listMessages.IndexOf(message)<listOpened.IndexOf(nameof(FormClaimEdit)),string.Join(" | ",listMessages));
		}

		///<summary>Not verbose (Procedures Not Billed's New Claims): no box from ClaimL; the window says all its claims in one message, with whose they are.</summary>
		[TestMethod]
		public void NotVerbose_NoBox_TheCountIsTheCallers() {
			(Patient patient,Procedure procedure)=NewCase(hasSecondary:true);
			CreateClaimDataWrapper? createClaimDataWrapper=null;
			List<string> listMessages=WindowRig.Run(() => createClaimDataWrapper=ClaimL.CreateClaimFromWrapper(false,GetWrapper(patient,procedure)));
			Assert.AreEqual("",string.Join(" | ",listMessages));
			Assert.AreEqual(2,Claims.Refresh(patient.PatNum).Count);
			Assert.AreEqual(2,createClaimDataWrapper!.CountClaimsCreated);
			Assert.AreEqual(2,createClaimDataWrapper.CountClaimsAttachmentsNotRead);
		}

		///<summary>A computer without an address of the API: the program does not ask whether there is one, so the claim is made and its attachments count as not read.</summary>
		[TestMethod]
		public void NoAddress_TheClaimIsMade_AndItsAttachmentsAreNotRead() {
			SetAddress(null);
			(Patient patient,Procedure procedure)=NewCase(hasSecondary:false);
			CreateClaimDataWrapper? createClaimDataWrapper=null;
			WindowRig.Run(() => createClaimDataWrapper=ClaimL.CreateClaimFromWrapper(false,GetWrapper(patient,procedure)));
			Assert.AreEqual(1,createClaimDataWrapper!.CountClaimsCreated);
			Assert.AreEqual(1,createClaimDataWrapper.CountClaimsAttachmentsNotRead);
		}

		private static Claim NewClaim(Patient patient,Procedure procedure) {
			CreateClaimDataWrapper createClaimDataWrapper=new CreateClaimDataWrapper();
			SetAddress(null);
			WindowRig.Run(() => createClaimDataWrapper=ClaimL.CreateClaimFromWrapper(false,GetWrapper(patient,procedure)));
			return Claims.GetClaim(Claims.Refresh(patient.PatNum).Single().ClaimNum);
		}

		private static SystemCapabilities GetServing() {
			SystemCapabilities systemCapabilities=new SystemCapabilities { ApiVersion="1.0" };
			new FakeProcedureAttachmentsApi().AddToCapabilities(systemCapabilities);
			Assert.IsTrue(ProcedureAttachmentsClient.IsServed(systemCapabilities));
			return systemCapabilities;
		}

		///<summary>The copy itself: no answer to either question is told, an API that is known not to serve the feature is not.</summary>
		[TestMethod]
		public void CopyToClaim_ToldOnlyWhenItCouldNotBeRead() {
			(Patient patient,Procedure procedure)=NewCase(hasSecondary:false);
			Claim claim=NewClaim(patient,procedure);
			int countReads=0;
			ProcedureAttachmentsClient procedureAttachmentsClient=new ProcedureAttachmentsClient(() => {
				countReads++;
				throw new ApiUnavailableException("getProcedureAttachments","The OpenPMS API does not answer.");
			});
			Assert.IsTrue(ProcedureAttachmentsClaim.CopyToClaim(claim,procedureAttachmentsClient,() => throw new ApiUnavailableException("getCapabilities","No answer.")).IsNotRead);
			Assert.IsTrue(ProcedureAttachmentsClaim.CopyToClaim(claim,procedureAttachmentsClient,() => null).IsNotRead,"What it serves could not be read.");
			Assert.IsFalse(ProcedureAttachmentsClaim.CopyToClaim(claim,procedureAttachmentsClient,() => new SystemCapabilities { ApiVersion="1.0" }).IsNotRead,"Known not to serve it.");
			Assert.AreEqual(0,countReads);
			ProcedureAttachmentsCopy procedureAttachmentsCopy=ProcedureAttachmentsClaim.CopyToClaim(claim,procedureAttachmentsClient,GetServing);
			Assert.IsTrue(procedureAttachmentsCopy.IsNotRead);
			Assert.AreEqual("",procedureAttachmentsCopy.Message);
			Assert.AreEqual(1,countReads);
			procedureAttachmentsClient=new ProcedureAttachmentsClient(() => throw new ApiException("getProcedureAttachments",500,"internal","","Refused."));
			Assert.IsTrue(ProcedureAttachmentsClaim.CopyToClaim(claim,procedureAttachmentsClient,GetServing).IsNotRead,"A refused read is told too.");
			Claim claimPreAuth=new Claim { ClaimNum=claim.ClaimNum,ClaimType="PreAuth" };
			Assert.IsFalse(ProcedureAttachmentsClaim.CopyToClaim(claimPreAuth,procedureAttachmentsClient,GetServing).IsNotRead,"A preauthorization carries nothing.");
		}

		[TestMethod]
		public void Texts_OneClaimSeveralAndABatch() {
			Assert.AreEqual(ONE+" "+ADD,ProcedureAttachmentsClaim.GetNotReadText(1));
			string several="3 claims are made, but attachments that the provider chose for their procedures could not be read and are not on them. "+ADD;
			Assert.AreEqual(several,ProcedureAttachmentsClaim.GetNotReadText(3));
			Assert.AreEqual("",ProcedureAttachmentsClaim.GetBatchText(0,new List<string>(),new List<string>()));
			Assert.AreEqual(several+"\r\nSynthetic, One\r\nSynthetic, Two\r\n\r\nSynthetic, Two: Some pictures.",
				ProcedureAttachmentsClaim.GetBatchText(3,new List<string> { "Synthetic, One","Synthetic, Two","Synthetic, One" },new List<string> { "Synthetic, Two: Some pictures." }));
		}
	}
}
