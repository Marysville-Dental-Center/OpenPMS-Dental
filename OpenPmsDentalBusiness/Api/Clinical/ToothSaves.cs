// MA-ROUTE-CHART (docs/specs/api-chart-clinical.md, 3.7 and 4.7): the tooth chart's marks through the OpenPMS API: what one button does to many teeth is one request;
// a drawing or a text is a plain row.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using System.Threading;

namespace OpenPmsDentalBusiness.Api.Clinical {
	public static class ToothSaves {
		private const string DoSet="Set";
		private const string DoAdd="Add";
		private const string DoClear="Clear";
		///<summary>The marks Run gathers, for its own thread and what it starts; null outside.</summary>
		private static readonly AsyncLocal<SetToothMarksRequest?> _asyncLocalRequest=new AsyncLocal<SetToothMarksRequest?>();

		///<summary>Runs the writers of ToothInitials (SetValue, SetValueQuick, ClearValue, ClearAllValuesForType, AddMovement) that make up one click, and saves what they do in
		///one request. Without the area on the API they write as always.</summary>
		public static void Run(long patNum,Action actionWrites) {
			if(!ClinicalCalls.IsOn() || _asyncLocalRequest.Value!=null) {
				actionWrites();
				return;
			}
			ClinicalCalls.IsRouted();//throws when the API cannot be used
			SetToothMarksRequest setToothMarksRequest=MakeRequest(patNum);
			_asyncLocalRequest.Value=setToothMarksRequest;
			try {
				actionWrites();
			}
			finally {
				_asyncLocalRequest.Value=null;
			}
			Send(setToothMarksRequest);
		}

		///<summary>READS-SETUP: a tooth that was dictated as missing. True: the API was told that it was dictated, and has entered it in the Audit Trail. False: that line is the caller's.</summary>
		public static bool SetMissingDictated(long patNum,string toothNum) {
			if(!ClinicalCalls.IsRouted() || !SecurityArea.AuditTrailMembers.AreTaken()) {
				ToothInitials.SetValue(patNum,toothNum,ToothInitialType.Missing);
				return false;
			}
			SetToothMarksRequest setToothMarksRequest=MakeRequest(patNum);
			setToothMarksRequest.IsDictated=true;
			setToothMarksRequest.Changes!.Add(new SetToothMarksRequestChangesItem { ToothNum=toothNum,InitialType=ToothInitialType.Missing.ToString(),Do=DoSet });
			Send(setToothMarksRequest);
			return true;
		}

		public static void Set(long patNum,string toothNum,ToothInitialType toothInitialType,float movement) {
			Change(patNum,toothNum,toothInitialType,DoSet,movement);
		}

		///<summary>Adds to the movement the tooth has as it is stored now.</summary>
		public static void Add(long patNum,string toothNum,ToothInitialType toothInitialType,float movement) {
			Change(patNum,toothNum,toothInitialType,DoAdd,movement);
		}

		public static void Clear(long patNum,string toothNum,ToothInitialType toothInitialType) {
			Change(patNum,toothNum,toothInitialType,DoClear,0);
		}

		///<summary>Every mark of the type of the whole mouth.</summary>
		public static void ClearType(long patNum,ToothInitialType toothInitialType) {
			Write(patNum,x => {
				string type=toothInitialType.ToString();
				x.Changes!.RemoveAll(y => y.InitialType==type);//The API clears first: what was set of this type before would come back.
				if(!x.ClearTypes!.Contains(type)) {
					x.ClearTypes.Add(type);
				}
			});
		}

		private static void Change(long patNum,string toothNum,ToothInitialType toothInitialType,string doWhat,float movement) {
			Write(patNum,x => x.Changes!.Add(new SetToothMarksRequestChangesItem { ToothNum=toothNum,InitialType=toothInitialType.ToString(),Do=doWhat,
				Movement=movement==0 ? (decimal?)null : (decimal)movement }));
		}

		private static void Write(long patNum,Action<SetToothMarksRequest> action) {
			SetToothMarksRequest? setToothMarksRequest=_asyncLocalRequest.Value;
			if(setToothMarksRequest!=null) {
				if(setToothMarksRequest.PatNum!=patNum) {
					throw new InvalidOperationException("The tooth marks of two patients are not one save.");
				}
				action(setToothMarksRequest);
				return;
			}
			ClinicalCalls.IsRouted();
			setToothMarksRequest=MakeRequest(patNum);
			action(setToothMarksRequest);
			Send(setToothMarksRequest);
		}

		private static SetToothMarksRequest MakeRequest(long patNum) {
			return new SetToothMarksRequest { PatNum=patNum,ClearTypes=new List<string>(),Changes=new List<SetToothMarksRequestChangesItem>() };
		}

		private static void Send(SetToothMarksRequest setToothMarksRequest) {
			if(setToothMarksRequest.ClearTypes!.Count==0 && setToothMarksRequest.Changes!.Count==0) {
				return;
			}
			ClinicalCalls.Save<JsonObject>(setToothMarksRequest,ApiOperations.SetToothMarks,setToothMarksRequest);
		}
	}
}
