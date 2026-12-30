// What DentalXChange is told of a claim when an attachment for it is begun, through ClaimConnect (SOAP, openAttachment) and through XConnect (JSON, /attachments/create), byte for byte, of the made-up practice of ClaimFileData
// (docs/port-notes/CLAIM-GOLDEN.md), without the sign-in. Nothing goes over the network: a stand-in takes the request. OPMS_CLAIMFILES_RECORD=1 writes the files anew. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using CodeBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Eclaims;
using Dea=OpenPmsDentalBusiness.DentalxchangePartnerService;

namespace M2CLAIMFORMTests {
	public partial class ClaimFileTests {
		private const string NARRATIVE="Synthetic narrative";
		private const string NARRATIVE_LINES="First line: teeth #3 & #4.\r\nSecond line <\"O'Brien\">\tafter a tab, é.\r\n";

		private static List<(ClaimFileCase Case,string Narrative)> GetAttachmentCases() {
			(ClaimFileCase,string) Make(string name,string claim,Func<(string,long,string,object)[]>? funcChanged=null,string narrative=NARRATIVE,params (PrefName PrefName,string Value)[] arraySettings) {
				return (new ClaimFileCase(name,claim) { Settings=arraySettings.ToDictionary(x => x.PrefName,x => x.Value),FuncChanged=funcChanged??(() => Array.Empty<(string,long,string,object)>()) },narrative);
			}
			(string,long,string,object)[] One(string table,long key,string column,object value) => new (string,long,string,object)[] { (table,key,column,value) };
			(string,long,string,object)[] InClinic(int useBilling) => new (string,long,string,object)[] { ("claim",Num("B"),"ClinicNum",ClaimFileData.ClinicNumNorth),
				("clinic",ClaimFileData.ClinicNumNorth,"UseBillAddrOnClaims",useBilling) };
			(PrefName,string) clinics=(PrefName.EasyNoClinics,"0");
			return new List<(ClaimFileCase,string)> {
				Make("primary","A"),
				Make("secondary","B"),
				Make("billing-address","A",null,NARRATIVE,(PrefName.UseBillingAddressOnClaims,"1"),(PrefName.PracticeBillingAddress,"7 Billing Way"),(PrefName.PracticeBillingCity,"Billton"),(PrefName.PracticeBillingST,"OR"),
					(PrefName.PracticeBillingZip,"97014-0014")),
				Make("clinic","B",() => InClinic(0),NARRATIVE,clinics),
				Make("clinic-billing-address","B",() => InClinic(1),NARRATIVE,clinics),
				Make("clinics-off","B",() => InClinic(1)),
				Make("provider-without-TIN","A",() => One("provider",ClaimFileData.ProvNumGroup,"UsingTIN",0)),
				Make("person-bills","A",() => One("claim",Num("A"),"ProvBill",ClaimFileData.ProvNumDana)),
				Make("no-date","A",() => One("claim",Num("A"),"DateService","0001-01-01")),
				Make("long-identifier","A",() => One("claim",Num("A"),"ClaimIdentifier","5012/6012-SAMPLE-ID-0001")),
				Make("narrative-lines","A",null,NARRATIVE_LINES),
				Make("no-narrative","A",null,""),
				Make("missing-subscriber","A",() => One("inssub",ClaimFileData.DictClaims["A"].InsSubNum,"Subscriber",999999)),
				Make("missing-insurance","A",() => One("claim",Num("A"),"InsSubNum",999999)),
				Make("missing-payer-id","A",() => One("carrier",ClaimFileData.CarrierNumFirst,"ElectID","")),
			};
		}

		private static string Attempt(ClaimFileCase claimFileCase,Func<Claim,string> func) {
			string text="";
			InCase(claimFileCase,() => {
				try {
					text=func(Claims.GetClaim(Num(claimFileCase.Claims[0])));
				}
				catch(TargetInvocationException ex) when(ex.InnerException is ODException odException) {
					text="REFUSED: "+odException.Message;
				}
				catch(ODException ex) {
					text="REFUSED: "+ex.Message;
				}
			});
			return text;
		}

		///<summary>The envelope as DeaSoapClient sends it, without its element Credentials.</summary>
		private static string MakeSoapAttachment(ClaimFileCase claimFileCase,string narrative) {
			return Attempt(claimFileCase,claim => SendSoapAttachment(
				(Dea.Attachment)typeof(ClaimConnect).GetMethod("BuildAttachmentRequest",BindingFlags.Static|BindingFlags.NonPublic)!.Invoke(null,new object[] { claim,narrative })!));
		}

		private static string SendSoapAttachment(Dea.Attachment attachment) {
			XConnectHandler xConnectHandler=new XConnectHandler();
			SoapCaller.HttpHandlerForTests=xConnectHandler;
			try {
				new DeaSoapClient { Url="https://example.com/" }.openAttachment(new Dea.Credentials { Client="",ServiceID="",Username="",Password="" },attachment);
			}
			catch(InvalidOperationException) {//the stand-in's answer is no envelope
			}
			finally {
				SoapCaller.HttpHandlerForTests=null;
			}
			string envelope=xConnectHandler.ListBodies.Single();
			string without=Regex.Replace(envelope,"<Credentials.*?</Credentials>","",RegexOptions.Singleline);
			Assert.AreNotEqual(envelope,without);
			return without;
		}

		///<summary>The envelope as the OpenPMS API writes it goes on with the sign-in beside it, and is otherwise the same byte for byte.</summary>
		[TestMethod]
		public void AnEnvelopeOfTheApi_GoesOnAsItCame() {
			string[] arrayPaths=System.IO.Directory.GetFiles(Folder,"Attachment-*.ClaimConnect.txt");
			int count=0;
			foreach(string envelope in arrayPaths.Select(x => System.IO.File.ReadAllText(x)).Where(x => !x.StartsWith("REFUSED",StringComparison.Ordinal))) {
				Assert.AreEqual(envelope,SendSoapAttachment(ClaimConnect.ReadAttachmentRequest(envelope)));
				count++;
			}
			Assert.IsTrue(count>=10,count+" envelopes");
			foreach(string text in new[] { "","{}","<a/>","<!DOCTYPE a [<!ENTITY b \"c\">]><attachment>&b;</attachment>" }) {
				Assert.AreEqual(LegacyRequests.TextNoText,Assert.ThrowsExactly<ODException>(() => ClaimConnect.ReadAttachmentRequest(text)).Message);
			}
		}

		private static string MakeXConnectAttachment(ClaimFileCase claimFileCase,string narrative) {
			return Attempt(claimFileCase,claim => XConnect.SerializeRequest(XConnect.MakeAttachmentCreate(claim,narrative)));
		}

		[TestMethod]
		public void Attachments_ByteForByte() {
			List<string> listProblems=new List<string>();
			foreach((ClaimFileCase claimFileCase,string narrative) in GetAttachmentCases()) {
				JsonObject jsonObject=JsonNode.Parse(WriteInput(claimFileCase,isX12:false))!.AsObject();
				jsonObject.Insert(2,"Narrative",narrative);
				Check("Attachment-"+claimFileCase.Name+".json",jsonObject.ToJsonString(ClaimFileData.Options),listProblems);
				Check("Attachment-"+claimFileCase.Name+".ClaimConnect.txt",MakeSoapAttachment(claimFileCase,narrative),listProblems);
				Check("Attachment-"+claimFileCase.Name+".XConnect.txt",MakeXConnectAttachment(claimFileCase,narrative),listProblems);
			}
			Finish(listProblems);
		}

		///<summary>A claim whose subscriber is gone stopped ClaimConnect's with an error; both say it in words now.</summary>
		[TestMethod]
		public void Attachments_WithoutASubscriber_AreRefusedInWords() {
			(ClaimFileCase claimFileCase,string narrative)=GetAttachmentCases().Single(x => x.Case.Name=="missing-subscriber");
			Assert.AreEqual("REFUSED: Invalid patient subscriber associated to claim.",MakeSoapAttachment(claimFileCase,narrative));
			Assert.AreEqual("REFUSED: Invalid patient subscriber associated to claim.",MakeXConnectAttachment(claimFileCase,narrative));
		}
	}
}
