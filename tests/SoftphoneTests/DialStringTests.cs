// What the softphone dials and what it reads of a caller (docs/specs/crm.md, section 4.1.3). Synthetic 555-01xx numbers only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace OpenPmsDentalBusiness.Softphone.Tests {
	[TestClass]
	public class DialStringTests {
		[TestMethod]
		public void Normalize_KeepsDigits_DropsPunctuation() {
			Assert.AreEqual("5550123",DialString.Normalize("555-0123"));
			Assert.AreEqual("2065550123",DialString.Normalize("(206) 555-0123"));
			Assert.AreEqual("+12065550123",DialString.Normalize("+1 206.555.0123"));
			Assert.AreEqual("*72",DialString.Normalize("*72"));
			Assert.AreEqual("5550199#",DialString.Normalize(" 555 0199# "));
		}

		[TestMethod]
		public void Normalize_911_IsANumberLikeAnyOther() {
			Assert.AreEqual("911",DialString.Normalize("911"));
		}

		[TestMethod]
		public void Normalize_RefusesAnythingElse() {
			Assert.IsNull(DialString.Normalize(""));
			Assert.IsNull(DialString.Normalize("   "));
			Assert.IsNull(DialString.Normalize(null));
			Assert.IsNull(DialString.Normalize("+"));
			Assert.IsNull(DialString.Normalize("555-0123 ext 4"));
			Assert.IsNull(DialString.Normalize("sip:5550123@pbx.example.com"));
			Assert.IsNull(DialString.Normalize("555+0123"),"a + only first");
			Assert.IsNull(DialString.Normalize("5550123\r\nVia: x"));
			Assert.IsNull(DialString.Normalize(new string('5',40)));
		}

		[TestMethod]
		public void ToUri_ByTransport() {
			Assert.AreEqual("sip:5550123@pbx.example.com:5061;transport=tls",DialString.ToUri("5550123","pbx.example.com",5061,SipTransportKind.Tls));
			Assert.AreEqual("sip:5550123@pbx.example.com:5060;transport=tcp",DialString.ToUri("5550123","pbx.example.com",5060,SipTransportKind.Tcp));
			Assert.AreEqual("sip:5550123@192.0.2.10:5060",DialString.ToUri("5550123","192.0.2.10",5060,SipTransportKind.Udp));
			Assert.AreEqual("sip:5550123@[2001:db8::10]:5060",DialString.ToUri("5550123","2001:db8::10",5060,SipTransportKind.Udp));
		}

		[TestMethod]
		public void CallerId_NameAndNumber() {
			CallerId.Parse("\"Jane Example\" <sip:5550123@pbx.example.com>",out string number,out string name);
			Assert.AreEqual("5550123",number);
			Assert.AreEqual("Jane Example",name);
			CallerId.Parse("<sip:+12065550142@pbx.example.com;user=phone>",out number,out name);
			Assert.AreEqual("+12065550142",number);
			Assert.AreEqual("",name);
			CallerId.Parse("sip:5550188@192.0.2.10:5060",out number,out name);
			Assert.AreEqual("5550188",number);
			CallerId.Parse("<tel:+1-206-555-0177;phone-context=example.com>",out number,out name);
			Assert.AreEqual("+12065550177",number);
			CallerId.Parse("Front Desk <sip:frontdesk@pbx.example.com>",out number,out name);
			Assert.AreEqual("",number,"a user part that is not a number shows as no number");
			Assert.AreEqual("Front Desk",name);
		}

		[TestMethod]
		public void CallerId_HostileAddress_IsCleanedAndCut() {
			CallerId.Parse("\"Evil\u0007\r\nName‮"+new string('x',200)+"\" <sip:555;drop=1@pbx.example.com>",out string number,out string name);
			Assert.IsFalse(name.Contains("\r") || name.Contains("\n") || name.Contains("\u0007") || name.Contains("‮"));
			Assert.IsTrue(name.Length<=CallerId.MaxLength);
			Assert.AreEqual("555",number);
			CallerId.Parse(new string('<',5000),out number,out name);
			Assert.AreEqual("",number);
			CallerId.Parse(null,out number,out name);
			Assert.AreEqual("",number);
			Assert.AreEqual("",name);
		}

		[TestMethod]
		public void CallStatusText() {
			System.DateTime start=new System.DateTime(2026,11,29,9,0,0,System.DateTimeKind.Utc);
			SoftphoneCall call=new SoftphoneCall(0,SoftphoneCallDirection.Outgoing,SoftphoneCallStatus.Connected,"5550123","",isSecure:true,200,"OK",0,
				start,start.AddSeconds(5),System.DateTime.MinValue);
			Assert.AreEqual("Connected (encrypted)",call.GetStatusText());
			Assert.AreEqual("1:05",call.GetDurationText(start.AddSeconds(70)));
			Assert.AreEqual("1:00:00",call.GetDurationText(start.AddSeconds(3605)));
			SoftphoneCall busy=new SoftphoneCall(0,SoftphoneCallDirection.Outgoing,SoftphoneCallStatus.Ended,"5550123","",false,486,"Busy Here",0,
				start,System.DateTime.MinValue,start.AddSeconds(3));
			Assert.AreEqual("Busy",busy.GetStatusText());
			Assert.AreEqual("",busy.GetDurationText(start.AddSeconds(9)));
			Assert.AreEqual("Wrong user name or password (403)",new SoftphoneRegistration(SoftphoneRegistrationState.Failed,403,"Forbidden").GetText());
			SoftphoneRegistration tlsFailed=new SoftphoneRegistration(SoftphoneRegistrationState.Failed,503,"TLS connect() error");
			StringAssert.StartsWith(tlsFailed.GetText(SipTransportKind.Tls),"The TLS connection to the phone system failed: TLS connect() error (503). Check");
			Assert.AreEqual("Not registered: TLS connect() error (503)",tlsFailed.GetText(SipTransportKind.Udp));
			Assert.AreEqual("Wrong user name or password (403)",new SoftphoneRegistration(SoftphoneRegistrationState.Failed,403,"Forbidden").GetText(SipTransportKind.Tls));
		}
	}
}
