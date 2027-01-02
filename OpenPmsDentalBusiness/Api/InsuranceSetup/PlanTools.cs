// MA-ROUTE-INS (docs/specs/api-insurance-setup.md, 3.3, 3.4, S8 and S9): the tools for many insurance plans through the OpenPMS API: merged, their subscribers moved,
// hidden, given another fee schedule or type, set all alike. The API checks every plan before the first write and writes the edit logs.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading;

namespace OpenPmsDentalBusiness.Api.InsuranceSetup {
	public static class PlanTools {
		public const string CodeBlueBookRowsDeleted="blue_book_rows_deleted";

		///<summary>InsPlans.Merge. The window has asked about the blue book rows.</summary>
		public static InsPlanMergeResult Merge(List<long> listPlanNums,long planNumInto) {
			InsPlanMergeResult insPlanMergeResult=new InsPlanMergeResult();
			JsonObject jsonObjectBody=InsuranceCalls.ToBody(new MergeInsPlansRequest { PlanNums=listPlanNums.Where(x => x!=planNumInto).Distinct().ToList() });
			jsonObjectBody[nameof(MergeInsPlansRequest.Answers)]=new JsonObject { [CodeBlueBookRowsDeleted]=InsuranceCalls.Yes };
			try {
				Rows.ShownRecords.AddETags<InsPlan>(jsonObjectBody,ApiOperations.MergeInsPlans,"insurance plan",listPlanNums.Append(planNumInto));
				JsonObject jsonObject=InsuranceCalls.SayingWhatIsGone("plans",() => InsuranceCalls.Post<JsonObject>(ApiOperations.MergeInsPlans,jsonObjectBody,nameof(InsPlan.PlanNum),planNumInto,
					InsuranceCalls.TimeoutMany));
				insPlanMergeResult.ListPlanNumsMerged=(jsonObject["MergedPlanNums"] as JsonArray??new JsonArray()).Select(x => SetupLists.SetupListsApi.GetLong(x)).ToList();
				insPlanMergeResult.ListErrors=(jsonObject["Refused"] as JsonArray??new JsonArray()).Select(x => (string?)x?["Reason"]??"").ToList();
			}
			catch(ApiException ex) {
				insPlanMergeResult.ExceptionStopped=ex;
			}
			return insPlanMergeResult;
		}

		public const string PathMove="/insplans/{PlanNum}/MoveSubscribers";
		///<summary>Each subscriber who is moved gets a new subscription. Server 1.0.0 takes an old one of the same subscriber and ID that nobody uses, with its end date: a family then has a coverage that is over.</summary>
		public const string FeatureNewSubscriptions="NewSubscriptions";
		///<summary>Tests only: answers in place of the capabilities.</summary>
		public static Func<bool>? FuncIsNewSubscriptionsOverride { get; set; }

		///<summary>Why this server may not move subscribers; "" when it may.</summary>
		public static string GetProblemOfMove() {
			return GetProblemOfMove(ApiConnection.GetCapabilities());
		}

		public static string GetProblemOfMove(SystemCapabilities? systemCapabilities) {
			bool isServed=FuncIsNewSubscriptionsOverride!=null ? FuncIsNewSubscriptionsOverride()
				: systemCapabilities!=null && ApiRouting.IsFeatureServed(systemCapabilities,PathMove,FeatureNewSubscriptions);
			return isServed ? "" : "This version of the OpenPMS API can give a subscriber an old coverage back that has ended. Nothing was moved. Update the OpenPMS API.";
		}

		///<summary>InsSubs.MoveSubscribers: a run of minutes, followed until it has ended. Returns the number of subscribers moved. Throws ApplicationException when it
		///was refused or stopped.</summary>
		public static long MoveSubscribers(long planNumFrom,long planNumInto) {
			string problem=GetProblemOfMove();
			if(problem!="") {
				throw new ApplicationException(problem);
			}
			return InsuranceCalls.Refusing(() => {
				InsPlanMoveRun insPlanMoveRun=InsuranceCalls.Post<InsPlanMoveRun>(ApiOperations.MoveInsPlanSubscribers,new MoveInsPlanSubscribersRequest { IntoPlanNum=planNumInto },
					nameof(InsPlan.PlanNum),planNumFrom);
				insPlanMoveRun=InsuranceRuns.Follow(insPlanMoveRun,x => x.State,x => InsuranceRuns.Read<InsPlanMoveRun>(ApiOperations.GetInsPlanMoveRun,x.RunNum));
				if(insPlanMoveRun.State!=InsuranceRuns.Done) {
					throw new ApiException(ApiOperations.GetInsPlanMoveRun.OperationId,200,"run_"+insPlanMoveRun.State.ToLowerInvariant(),"",
						insPlanMoveRun.Message=="" ? "The move stopped. Start it again to move the subscribers left." : insPlanMoveRun.Message);
				}
				return (long)insPlanMoveRun.SubscribersMoved;
			});
		}

		public static void HideUnused() {
			InsuranceCalls.Post<InsPlanCount>(ApiOperations.HideUnusedInsPlans,timeout:InsuranceCalls.TimeoutMany);
		}

		///<summary>InsPlans.ChangeFeeScheds. isBlueBook: null leaves "Use Blue Book" as it is. Returns the number of plans changed.</summary>
		public static long ChangeFeeSched(List<long> listPlanNums,long feeSchedNum,FeeScheduleType feeScheduleType,bool? isBlueBook) {
			return InsuranceCalls.Refusing(() => InsuranceCalls.Post<InsPlanCount>(ApiOperations.ChangeInsPlansFeeSched,new ChangeInsPlansFeeSchedRequest {
				PlanNums=listPlanNums.Distinct().ToList(),FeeSchedType=feeScheduleType.ToString(),FeeSchedNum=SetupLists.SetupListCalls.ToKey(feeSchedNum),
				IsBlueBookEnabled=isBlueBook },timeout:InsuranceCalls.TimeoutMany).Count);
		}

		///<summary>InsPlans.ChangeInsPlanTypes, with the percentages a flat copay or capitation plan does not use.</summary>
		public static long ChangePlanType(List<long> listPlanNums,string planType) {
			return InsuranceCalls.Refusing(() => InsuranceCalls.Post<InsPlanCount>(ApiOperations.ChangeInsPlansPlanType,new ChangeInsPlansPlanTypeRequest {
				PlanNums=listPlanNums.Distinct().ToList(),PlanType=planType },timeout:InsuranceCalls.TimeoutMany).Count);
		}

		///<summary>One of the practice's defaults on every plan: exactly one of the request's fields.</summary>
		public static long SetAll(SetAllInsPlansRequest setAllInsPlansRequest) {
			return InsuranceCalls.Post<InsPlanCount>(ApiOperations.SetAllInsPlans,setAllInsPlansRequest,timeout:InsuranceCalls.TimeoutMany).Count;
		}

		public static long SetAllAssignBen(bool isAssignBen) {
			return InsuranceCalls.Post<InsPlanCount>(ApiOperations.SetAllInsSubsAssignBen,new SetAllInsSubsAssignBenRequest { AssignBen=isAssignBen },
				timeout:InsuranceCalls.TimeoutMany).Count;
		}
	}

	///<summary>The tools the API runs by itself, while the program asks how far they are (a move of subscribers, the fee tools).</summary>
	public static class InsuranceRuns {
		public const string Running="Running";
		public const string Done="Done";
		public const string Cancelled="Cancelled";
		///<summary>Between two questions how far a run is. Tests make it short.</summary>
		public static TimeSpan Interval { get; set; }=TimeSpan.FromSeconds(1);
		///<summary>So many times in a row the API may give no answer before the program stops asking; the run goes on without it.</summary>
		private const int FAILURES_MAX=5;

		public static T Read<T>(ApiOperation apiOperation,long runNum) where T:class {
			return SetupLists.SetupListCalls.Send<T>(new ApiCall(apiOperation) { PathValues=SetupLists.SetupListCalls.Path("RunNum",runNum) }).Value!;
		}

		///<summary>Asks until the run has ended, on the caller's thread, which is a progress window's or one the window waits for as before. Returns the run as it
		///ended.</summary>
		public static T Follow<T>(T run,Func<T,string> funcGetState,Func<T,T> funcRead,Action<T>? actionProgress=null) where T:class {
			int countFailures=0;
			int countAsked=0;
			while(funcGetState(run)==Running) {
				actionProgress?.Invoke(run);
				Thread.Sleep(countAsked++<5 ? Interval/5 : Interval);//most tools take less than a second, and staff wait for them
				try {
					run=funcRead(run);
					countFailures=0;
				}
				catch(ApiException ex) when((ex.Status==0 || ex.Status>=500) && ++countFailures<FAILURES_MAX) {
					//asked again
				}
			}
			return run;
		}
	}
}
