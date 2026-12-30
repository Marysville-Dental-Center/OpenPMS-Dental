// PREDET-2 (docs/specs/predetermination-decision.md): the program's way to the OpenPMS API's predeterminations: a client for this sign-in's
// session when the computer has an API address (null when it has none: the Predet column is hidden and Open Dental's [PreAuth] behaviour stays),
// and a read off the UI thread. The decisions and states themselves are the API's (PredetClient); what they mean is PredetLogic's.
// PREDET-CATCHUP (docs/specs/catch-up-program.md, section 4): the catch-up at sign-in, run by the main window's thread (RunCatchUp).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using CodeBase;
using Task=System.Threading.Tasks.Task;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Workflow;

namespace OpenPmsDental {
	public static class PredetL {
		///<summary>A client for this sign-in's session, or null when this computer has no OpenPMS API address.</summary>
		public static PredetClient? CreateClient() {
			if(ApiConnection.GetAddress()==null) {
				return null;
			}
			return new PredetClient(ApiConnection.GetSession,ApiConnection.GetCapabilities,ApiConnection.GetAddressText());
		}

		///<summary>Whether the signed-in user may decide (the API checks it again on every decision).</summary>
		public static bool CanDecide() {
			return Security.IsAuthorized(EnumPermType.PredeterminationDecide,suppressMessage:true);
		}

		///<summary>The patient's states read on a worker thread; null when there is no API address. Never throws for the API's failures (the read
		///says why it is not shown). Design section 8 (F7): with the states, the procedures only declined treatment options hold, from the database
		///(PredetRead.DeclinedOnly), so the column, the marker, the reminder and the tag read them as the API's DeclinedOption. With the treatment plans
		///read through the API its own states are enough.</summary>
		public static Task<PredetRead?> ReadAsync(long patNum) {
			PredetClient? predetClient=CreateClient();
			if(predetClient==null || patNum<=0) {
				return Task.FromResult<PredetRead?>(null);
			}
			return Task.Run<PredetRead?>(() => {
				PredetRead predetRead=predetClient.Read(patNum);
				if(predetRead.IsShown && !ApiRouting.IsReadRouted(ApiArea.TreatmentPlans)) {//else the API's states say it (PLAIN-READS)
					predetRead.DeclinedOnly=TreatPlanDeclines.GetDeclinedOnlyForPat(patNum);
				}
				return predetRead;
			});
		}

		///<summary>PREDET-CATCHUP: the deferred predeterminations due across patients, made and sent once each, on one computer at a time (the lease in
		///forksetting). On the sign-in thread, never the UI thread. Nothing without an API address, without a session (logged), or when the API does
		///not list listDueWorkflowPredeterminations (the per-patient catch-up remains); a 403 or the API not answering is logged and skipped. Each
		///patient as the Treatment Plan module's per-patient catch-up runs it (PredetPreAuths.RunAndReport, no renewals). Stops when the user signs out.
		///Null when nothing was tried.</summary>
		public static PredetCatchUpResult? RunCatchUp() {
			if(ApiConnection.GetAddress()==null || Security.CurUser==null) {
				return null;
			}
			long generationSignIn=ApiConnection.GetGenerationSignIn();
			SystemCapabilities? systemCapabilities;
			try {
				systemCapabilities=ApiConnection.GetCapabilitiesOpening();
			}
			catch(ApiException ex) {
				ApiLog.Write("PREDET: the catch-up at sign-in is skipped: no OpenPMS API session: "+ex.ToLogLine());
				return null;
			}
			if(!PredetClient.IsDueServed(systemCapabilities)) {
				ApiLog.Write("PREDET: the catch-up at sign-in is skipped: the API does not list "+ApiOperations.ListDueWorkflowPredeterminations.OperationId+".");
				return null;
			}
			PredetClient predetClient=new PredetClient(() => ApiConnection.GetSession(generationSignIn),ApiConnection.GetCapabilities,
				ApiConnection.GetAddressText());
			string owner=PredetCatchUpLease.GetOwner(ODEnvironment.MachineName,Environment.ProcessId);
			int quietMinutes=PredetSettings.GetQuietMinutes();
			PredetCatchUpResult run(PredetCatchUpLease predetCatchUpLease) {
				return PredetCatchUp.Run(predetCatchUpLease,() => predetClient.ReadDue(quietMinutes),
					patNum => PredetPreAuths.RunAndReport(predetClient,patNum,new List<long>(),DateTimeOffset.Now),ApiLog.Write,
					() => ApiConnection.GetGenerationSignIn()==generationSignIn);
			}
			if(OpenPmsDentalBusiness.Api.SetupLists.SetupListCalls.IsDirect()) {
				return run(PredetCatchUpLease.CreateForDatabase(owner));
			}
			//MA-ROUTE-2: the lease is in the settings' table, which the OpenPMS API writes.
			ApiSession apiSessionLease;
			try {
				apiSessionLease=ApiConnection.OpenApart();
			}
			catch(ApiException ex) {
				ApiLog.Write("PREDET: the catch-up at sign-in is skipped: no session for its lease: "+ex.ToLogLine());
				return null;
			}
			try {
				return run(PredetCatchUpLease.CreateForApi(() => apiSessionLease,owner));
			}
			finally {
				apiSessionLease.SignOut();//never throws an ApiException
			}
		}
	}
}
