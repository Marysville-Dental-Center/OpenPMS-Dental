// Scheduling releases through the OpenPMS API: the operations the program calls. Package SREL-1 (docs/specs/scheduling-releases.md). Notes are
// patient data: never logged; only operation names, numbers and states are.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace OpenPmsDentalBusiness.Api.Scheduling {
	///<summary>The scheduling release operations through one session (funcSession: ApiConnection.GetSession in the program, a test's session in the
	///tests). Synchronous: callers run it off the UI thread. Throws ApiException (its kinds) for a refusal or the API down, and
	///SchedulingReleaseNotServedException when the API does not offer releases.</summary>
	public sealed class SchedulingReleaseApiClient {
		public const int PageSize=100;
		public const int MaxListItems=2000;
		public const string MessageNotServed="The OpenPMS API does not offer scheduling releases, which this version of Open PMS uses. Check the "
			+"OpenPMS API's version.";
		///<summary>The operations SREL-1 needs; the group, the column and the filter show only when the server offers every one.</summary>
		public static IReadOnlyList<string> OperationIds { get; }=Array.AsReadOnly(new[] {
			ApiOperations.ListSchedulingReleases.OperationId,ApiOperations.CreateSchedulingRelease.OperationId,
			ApiOperations.GetSchedulingRelease.OperationId,ApiOperations.UpdateSchedulingRelease.OperationId,
			ApiOperations.WithdrawSchedulingRelease.OperationId,ApiOperations.PreviewSchedulingReleaseSlots.OperationId });

		///<summary>SREL-3: the resource and the feature a server lists in its capabilities when it serves a release's AnyTime (OpenPMS-Dental-API a42e536).
		///</summary>
		public const string ResourcePath="/scheduling/releases";
		public const string FeatureAnyTime="AnyTime";
		public const string MessageAnyTimeNotServed="The OpenPMS API does not offer a release at any time in the provider's schedule. Choose Patient books "
			+"online, or check the OpenPMS API's version.";
		private readonly Func<ApiSession> _funcSession;
		private bool? _isServed;
		private bool _isAnyTimeServed;

		public SchedulingReleaseApiClient(Func<ApiSession> funcSession) {
			_funcSession=funcSession;
		}

		///<summary>Whether the server offers every operation of OperationIds (read once from getCapabilities).</summary>
		public bool IsServed() {
			if(_isServed==null) {
				SystemCapabilities systemCapabilities=_funcSession().Send<SystemCapabilities>(new ApiCall(ApiOperations.GetCapabilities)).Value!;
				_isServed=ApiRouting.IsApiVersionSupported(systemCapabilities.ApiVersion) && ApiRouting.IsServed(systemCapabilities,OperationIds);
				_isAnyTimeServed=_isServed.Value && ApiRouting.IsFeatureServed(systemCapabilities,ResourcePath,FeatureAnyTime);
			}
			return _isServed.Value;
		}

		///<summary>SREL-3: whether the server serves a release's AnyTime (the capabilities list the feature for /scheduling/releases; read with IsServed).
		///</summary>
		public bool IsAnyTimeServed() {
			return IsServed() && _isAnyTimeServed;
		}

		private void CheckServed() {
			if(!IsServed()) {
				throw new SchedulingReleaseNotServedException(MessageNotServed);
			}
		}

		///<summary>Every release of one patient, any state, page by page (the Chart's Planned Appts tab).</summary>
		public List<SchedulingRelease> ListForPatient(long patNum) {
			return List(new KeyValuePair<string,string>("PatNum",patNum.ToString(CultureInfo.InvariantCulture)));
		}

		///<summary>The releases in one state (SchedulingReleaseLogic.State...), page by page, at most MaxListItems; clinicNum 0 for every clinic.</summary>
		public List<SchedulingRelease> ListInState(string state,long clinicNum) {
			List<KeyValuePair<string,string>> listQuery=new List<KeyValuePair<string,string>> { new KeyValuePair<string,string>("State",state) };
			if(clinicNum>0) {
				listQuery.Add(new KeyValuePair<string,string>("ClinicNum",clinicNum.ToString(CultureInfo.InvariantCulture)));
			}
			return List(listQuery.ToArray());
		}

		private List<SchedulingRelease> List(params KeyValuePair<string,string>[] arrayFilters) {
			CheckServed();
			List<SchedulingRelease> listReleases=new List<SchedulingRelease>();
			for(int offset=0;offset<MaxListItems;offset+=PageSize) {
				List<KeyValuePair<string,string>> listQuery=new List<KeyValuePair<string,string>>(arrayFilters) {
					new KeyValuePair<string,string>("Offset",offset.ToString(CultureInfo.InvariantCulture)),
					new KeyValuePair<string,string>("Limit",PageSize.ToString(CultureInfo.InvariantCulture)),
				};
				SchedulingReleaseList schedulingReleaseList=_funcSession().Send<SchedulingReleaseList>(
					new ApiCall(ApiOperations.ListSchedulingReleases) { Query=listQuery }).Value!;
				listReleases.AddRange(schedulingReleaseList.Items);
				if(schedulingReleaseList.Items.Count<PageSize || string.IsNullOrEmpty(schedulingReleaseList.Next)) {
					break;
				}
			}
			return listReleases.Take(MaxListItems).ToList();
		}

		///<summary>One release with its ETag (getSchedulingRelease).</summary>
		public ApiResponse<SchedulingRelease> Get(long releaseNum) {
			CheckServed();
			return _funcSession().Send<SchedulingRelease>(new ApiCall(ApiOperations.GetSchedulingRelease) {
				PathValues=new Dictionary<string,long> { { "ReleaseNum",releaseNum } },
			});
		}

		///<summary>Makes a release (createSchedulingRelease). idempotencyKey: one per save, so a retry replays the first answer.</summary>
		public ApiResponse<SchedulingRelease> Create(SchedulingReleaseCreate schedulingReleaseCreate,string idempotencyKey) {
			CheckServed();
			return _funcSession().Send<SchedulingRelease>(new ApiCall(ApiOperations.CreateSchedulingRelease) {
				IdempotencyKey=idempotencyKey,
				Body=schedulingReleaseCreate,
			});
		}

		///<summary>Changes a release (updateSchedulingRelease with If-Match): only the fields set. A 412 throws ApiException: someone changed it since
		///eTag was read. listNullFields: the fields sent as null, to clear them (SchedulingReleaseLogic.ToUpdate).</summary>
		public ApiResponse<SchedulingRelease> Update(long releaseNum,string eTag,SchedulingReleaseUpdate schedulingReleaseUpdate,
			IReadOnlyCollection<string>? listNullFields=null)
		{
			CheckServed();
			return _funcSession().Send<SchedulingRelease>(new ApiCall(ApiOperations.UpdateSchedulingRelease) {
				PathValues=new Dictionary<string,long> { { "ReleaseNum",releaseNum } },
				IfMatch=eTag,
				Body=schedulingReleaseUpdate,
				NullFields=listNullFields!=null && listNullFields.Count>0 ? listNullFields : null,
			});
		}

		///<summary>Withdraws a release (withdrawSchedulingRelease with If-Match), or with handToStaff withdraws a self-schedule release and makes a
		///staff-schedule one with preferences, which is returned.</summary>
		public ApiResponse<SchedulingRelease> Withdraw(long releaseNum,string eTag,bool handToStaff,SchedulingReleasePreferences? preferences,
			string? noteStaff,bool notify,string idempotencyKey)
		{
			CheckServed();
			return _funcSession().Send<SchedulingRelease>(new ApiCall(ApiOperations.WithdrawSchedulingRelease) {
				PathValues=new Dictionary<string,long> { { "ReleaseNum",releaseNum } },
				IfMatch=eTag,
				IdempotencyKey=idempotencyKey,
				Body=new WithdrawSchedulingReleaseRequest { HandToStaff=handToStaff,Preferences=handToStaff ? preferences : null,
					NoteStaff=handToStaff ? noteStaff : null,Notify=notify },
			});
		}

		///<summary>The open times the options typed would give from dateFrom for days days (previewSchedulingReleaseSlots); changes nothing.</summary>
		public SchedulingReleasePreview Preview(SchedulingReleaseCreate schedulingReleaseCreate,DateTime dateFrom,int days) {
			CheckServed();
			return _funcSession().Send<SchedulingReleasePreview>(new ApiCall(ApiOperations.PreviewSchedulingReleaseSlots) {
				Query=new List<KeyValuePair<string,string>> {
					new KeyValuePair<string,string>("From",dateFrom.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture)),
					new KeyValuePair<string,string>("Days",days.ToString(CultureInfo.InvariantCulture)),
				},
				IdempotencyKey=Guid.NewGuid().ToString("N"),
				Body=schedulingReleaseCreate,
			}).Value!;
		}
	}

	///<summary>What a save did.</summary>
	public enum SchedulingReleaseSaveKind {
		Nothing,
		Created,
		Updated,
		Withdrawn,
		HandedToStaff,
		Replaced,
	}

	///<summary>The window's save of the Scheduling group (docs/specs/scheduling-releases.md, section 3): what the group's values ask of the release the
	///planned appointment has. Throws what the client throws; the release the API answered is in Release (null when none is open any more).</summary>
	public sealed class SchedulingReleaseSave {
		public SchedulingReleaseSaveKind Kind;
		public SchedulingRelease? Release;
		public string ETag="";

		///<summary>schedulingRelease and eTag: the release the group shows (null when none), as read when the window opened. keyBase: one per click of
		///OK, so a retry of the same save replays the first answers.</summary>
		public static SchedulingReleaseSave Run(SchedulingReleaseApiClient client,SchedulingReleaseDraft draft,SchedulingRelease? schedulingRelease,
			string eTag,long plannedAptNum,string keyBase)
		{
			SchedulingReleaseSave save=new SchedulingReleaseSave { Release=schedulingRelease,ETag=eTag };
			//SREL-3: never sent to a server that would read the release without AnyTime (and so take the provider's defaults).
			if(draft.Choice==SchedulingReleaseChoice.PatientBooks && draft.IsAnyTime && !client.IsAnyTimeServed()) {
				throw new SchedulingReleaseNotServedException(SchedulingReleaseApiClient.MessageAnyTimeNotServed);
			}
			bool isOpen=schedulingRelease!=null && SchedulingReleaseLogic.IsOpen(schedulingRelease);
			if(!isOpen) {
				if(draft.Choice==SchedulingReleaseChoice.NotReleased) {
					return save;
				}
				ApiResponse<SchedulingRelease> responseCreate=client.Create(SchedulingReleaseLogic.ToCreate(draft,plannedAptNum),keyBase+"-c");
				return new SchedulingReleaseSave { Kind=SchedulingReleaseSaveKind.Created,Release=responseCreate.Value,ETag=responseCreate.ETag };
			}
			if(!SchedulingReleaseLogic.IsModeChange(draft,schedulingRelease!)) {
				SchedulingReleaseUpdate? update=SchedulingReleaseLogic.ToUpdate(draft,schedulingRelease!,out List<string> listNullFields);
				if(update==null) {
					return save;
				}
				ApiResponse<SchedulingRelease> responseUpdate=client.Update(schedulingRelease!.ReleaseNum,eTag,update,listNullFields);
				return new SchedulingReleaseSave { Kind=SchedulingReleaseSaveKind.Updated,Release=responseUpdate.Value,ETag=responseUpdate.ETag };
			}
			bool isSelf=schedulingRelease!.Mode==SchedulingReleaseLogic.ModeSelf;
			if(isSelf && draft.Choice==SchedulingReleaseChoice.StaffSchedule) {
				//The API's own move: withdraws the self-schedule release and makes the staff one in one step.
				SchedulingReleasePreferences preferences=SchedulingReleaseLogic.ToCreate(draft,plannedAptNum).Preferences!;
				ApiResponse<SchedulingRelease> responseHand=client.Withdraw(schedulingRelease.ReleaseNum,eTag,handToStaff:true,preferences,
					draft.NoteStaff=="" ? null : draft.NoteStaff,draft.Notify,keyBase+"-h");
				return new SchedulingReleaseSave { Kind=SchedulingReleaseSaveKind.HandedToStaff,Release=responseHand.Value,ETag=responseHand.ETag };
			}
			ApiResponse<SchedulingRelease> responseWithdraw=client.Withdraw(schedulingRelease.ReleaseNum,eTag,handToStaff:false,null,null,draft.Notify,
				keyBase+"-w");
			if(draft.Choice==SchedulingReleaseChoice.NotReleased) {
				return new SchedulingReleaseSave { Kind=SchedulingReleaseSaveKind.Withdrawn,Release=responseWithdraw.Value,ETag=responseWithdraw.ETag };
			}
			ApiResponse<SchedulingRelease> responseNew=client.Create(SchedulingReleaseLogic.ToCreate(draft,plannedAptNum),keyBase+"-c");
			return new SchedulingReleaseSave { Kind=SchedulingReleaseSaveKind.Replaced,Release=responseNew.Value,ETag=responseNew.ETag };
		}
	}

	///<summary>The ASAP List's Remove for a planned appointment (docs/specs/scheduling-releases.md, section 3, "ASAP is the appointment's"): the
	///appointment's priority is the one record of ASAP, so an open staff release with an ASAP or Soon urgency is lowered to Routine, as the window's
	///ASAP box would. Throws what the client throws.</summary>
	public static class SchedulingReleaseAsapRemoval {
		///<summary>True when a release was changed; false when the planned appointment has no open staff release with an ASAP urgency, or the API
		///does not offer releases.</summary>
		public static bool Run(SchedulingReleaseApiClient client,long patNum,long plannedAptNum,string keyBase) {
			if(!client.IsServed()) {
				return false;
			}
			SchedulingReleaseLogic.GetShownByPlannedApt(client.ListForPatient(patNum)).TryGetValue(plannedAptNum,out SchedulingRelease? schedulingRelease);
			if(schedulingRelease==null || !SchedulingReleaseLogic.IsOpen(schedulingRelease) || schedulingRelease.Mode!=SchedulingReleaseLogic.ModeStaff) {
				return false;
			}
			ApiResponse<SchedulingRelease> response=client.Get(schedulingRelease.ReleaseNum);
			SchedulingReleaseDraft draft=SchedulingReleaseLogic.ToDraft(response.Value);
			if(!SchedulingReleaseLogic.IsAsap(draft.Urgency)) {
				return false;
			}
			draft.Urgency=SchedulingReleaseLogic.UrgencyAfterAsapBox(false,draft.Urgency);
			SchedulingReleaseSave.Run(client,draft,response.Value,response.ETag,plannedAptNum,keyBase);
			return true;
		}
	}

	///<summary>The OpenPMS API does not offer scheduling releases.</summary>
	public sealed class SchedulingReleaseNotServedException:Exception {
		public SchedulingReleaseNotServedException(string message):base(message) {
		}
	}
}
