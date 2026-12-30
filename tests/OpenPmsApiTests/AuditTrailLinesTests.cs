// READS-SETUP (docs/port-notes/READS-SETUP.md, "The lines of the Audit Trail"): which lines the OpenPMS API is told, by kind, and which the program goes on writing itself. No database and no API: the
// requests are taken here. Synthetic numbers.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using System.Threading;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.SecurityArea;
using AuditTrailLines=OpenPmsDentalBusiness.Api.SecurityArea.AuditTrailLines;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class AuditTrailLinesTests {
		private readonly List<string> _listSent=new List<string>();
		private AuditTrailLines _auditTrailLines=null!;
		private PrintLogQueue _queue=null!;

		[TestInitialize]
		public void TestInitialize() {
			Security.CurUser=new Userod { UserNum=7,UserName="Example" };
			ApiRouting.FuncIsReadRoutedOverride=x => true;
			ApiRouting.FuncIsRoutedOverride=x => true;
			_queue=new PrintLogQueue((body,key,generation) => {
				lock(_listSent) {
					_listSent.Add(ToText(body));
				}
			},() => 1,TimeProvider.System,x => { },"AUDIT-LINES");
			_auditTrailLines=new AuditTrailLines(_queue);
		}

		[TestCleanup]
		public void TestCleanup() {
			ApiRouting.FuncIsReadRoutedOverride=null;
			ApiRouting.FuncIsRoutedOverride=null;
			SecurityCalls.FuncAnswerOverride=null;
			Security.CurUser=null;
		}

		private static string ToText(JsonObject body) {
			return string.Join(";",body["Lines"]!.AsArray().Select(x => string.Join(" ",x!.AsObject().OrderBy(y => y.Key!="Kind").ThenBy(y => y.Key,StringComparer.Ordinal).Select(y => y.Value!.ToString()))));
		}

		private bool Tell(EnumPermType permType,string text,long patNum=0,long fKey=0,long userNum=7,LogSources logSource=LogSources.None) {
			return _auditTrailLines.TryTell(new SecurityLog { PermType=permType,LogText=text,PatNum=patNum,FKey=fKey,UserNum=userNum,LogSource=logSource });
		}

		private string TakeSent() {
			Assert.IsTrue(SpinWait.SpinUntil(() => _queue.CountQueued()==0,TimeSpan.FromSeconds(30)),"The queue empties.");
			lock(_listSent) {
				string sent=string.Join("|",_listSent);
				_listSent.Clear();
				return sent;
			}
		}

		[TestMethod]
		public void AWindow_IsToldByItsName_AnyOtherLineIsNot() {
			Assert.IsTrue(Tell(EnumPermType.Setup,"Counties") && Tell(EnumPermType.Billing,"") && Tell(EnumPermType.DefEdit,"Defs") && Tell(EnumPermType.DefEdit,"Definitions.") && Tell(EnumPermType.Setup,"Definitions"));
			Assert.AreEqual("WindowOpened Counties|WindowOpened Billing|WindowOpened Definitions|WindowOpened Definitions|WindowOpened ProcedureCodeCategories",TakeSent());
			Assert.IsFalse(Tell(EnumPermType.Setup,"A text that nobody knows"));
			Assert.IsFalse(Tell(EnumPermType.DefEdit,"Counties"),"The permission belongs to it.");
			Assert.IsFalse(Tell(EnumPermType.Setup,"Counties",fKey:5),"A line of a record is another one.");
			Assert.IsFalse(Tell(EnumPermType.Setup,"Counties",userNum:8),"The API enters it for the user who is signed in.");
			Assert.IsFalse(Tell(EnumPermType.Setup,"Counties",logSource:LogSources.HL7));
			Assert.AreEqual("",TakeSent());
		}

		[TestMethod]
		public void AModule_IsToldWhenItShowsAnotherPatient_NotWhenItIsRefreshed() {
			Assert.IsTrue(Tell(EnumPermType.ChartModule,"",901) && Tell(EnumPermType.ChartModule,"",901) && Tell(EnumPermType.TPModule,"",901) && Tell(EnumPermType.ChartModule,"",902) && Tell(EnumPermType.AccountModule,"",902));
			Assert.AreEqual("ModuleOpened Chart 901|ModuleOpened TreatPlan 901|ModuleOpened Chart 902|ModuleOpened Account 902",TakeSent());
			_auditTrailLines.EndSignIn(TimeSpan.FromSeconds(5));
			Assert.IsTrue(Tell(EnumPermType.ChartModule,"",902) && Tell(EnumPermType.PatientSelected,"Patient selected.",902));
			Assert.AreEqual("ModuleOpened Chart 902|PatientSelected 902",TakeSent(),"Whoever signs in next opens it anew.");
			Assert.IsFalse(Tell(EnumPermType.ChartModule,"Something else",902));
		}

		///<summary>As this build is: the program writes everything itself.</summary>
		[TestMethod]
		public void SwitchedOff_NothingIsTold() {
			ApiRouting.FuncIsReadRoutedOverride=x => false;
			Assert.IsFalse(Tell(EnumPermType.Setup,"Counties") || Tell(EnumPermType.ChartModule,"",901));
			bool isOwn=false;
			AuditTrailLines.Enter(new ApiAuditLine { Kind="CameraButtonLearned" },() => isOwn=true);
			SecurityCalls.FuncAnswerOverride=x => throw new InvalidOperationException("Nothing is asked.");
			AuditTrailLines.EnterBefore(new ApiAuditLine { Kind="AutoNotesExported" });
			Assert.IsTrue(isOwn);
			Assert.AreEqual("",TakeSent());
		}

		[TestMethod]
		public void ANumberOfTheCardCompany_GoesOnlyAsOne() {
			Assert.AreEqual("AB-12_3.4",AuditTrailLines.ToReference("AB-12_3.4"));
			foreach(string? number in new[] { null,""," ","payment 5","12/3",new string('1',65) }) {
				Assert.IsNull(AuditTrailLines.ToReference(number),number);
			}
		}

		[TestMethod]
		public void BeforeDataLeave_TheLineIsThere_OrTheReasonIsThrown() {
			List<string> listBodies=new List<string>();
			SecurityCalls.FuncAnswerOverride=x => {
				listBodies.Add(x.Operation.OperationId+" "+ToText((JsonObject)x.Body!)+" "+(string.IsNullOrEmpty(x.IdempotencyKey) ? "without a key" : "with a key"));
				return null;
			};
			AuditTrailLines.EnterBefore(new ApiAuditLine { Kind="ImageExported",DocNum=901,MountNum=31 });
			Assert.AreEqual("logAuditLines ImageExported 901 31 with a key",listBodies.Single());
			SecurityCalls.FuncAnswerOverride=x => throw new ApiException("logAuditLines",503,"audit_unavailable","","Not entered.");
			Assert.AreEqual("audit_unavailable",Assert.ThrowsExactly<ApiException>(() => AuditTrailLines.EnterBefore(new ApiAuditLine { Kind="CcdCreated",PatNum=901 })).Code);
		}
	}
}
