// The softphone's settings files (docs/specs/crm.md, section 4.1.4): the round trip, the password never in plain text, a hostile or bad file
// refused whole, no file is off. Fictional server names (example.com) and accounts only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using CodeBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace OpenPmsDentalBusiness.Softphone.Tests {
	[TestClass]
	public class SettingsTests {
		private const string Password="Example-Sip-Secret-0123";
		private string _folder="";

		[TestInitialize]
		public void Init() {
			_folder=Path.Combine(Path.GetTempPath(),"SoftphoneSettingsTests_"+Guid.NewGuid().ToString("N"));
			Directory.CreateDirectory(_folder);
		}

		[TestCleanup]
		public void Cleanup() {
			try {
				Directory.Delete(_folder,true);
			}
			catch(IOException) {
				//a temp folder only
			}
		}

		private static SoftphoneSettings CreateSettings() {
			SoftphoneSettings settings=new SoftphoneSettings {
				IsEnabled=true,
				Server="pbx.example.com",
				Port=5061,
				Transport=SipTransportKind.Tls,
				UserName="frontdesk01",
				VerifyServerCertificate=true,
			};
			settings.SetPassword(Password);
			return settings;
		}

		[TestMethod]
		public void NoFile_IsOff() {
			SoftphoneSettingsReadResult readResult=SoftphoneSettingsFile.Read(Path.Combine(_folder,SoftphoneSettingsFile.FileName));
			Assert.IsFalse(readResult.IsFileFound);
			Assert.IsFalse(readResult.IsRefused);
			Assert.IsFalse(readResult.Settings.IsEnabled);
			Assert.AreEqual(SipTransportKind.Tls,readResult.Settings.Transport,"TLS is the default transport");
		}

		[TestMethod]
		public void RoundTrip_KeepsEveryValue() {
			string path=SoftphoneSettingsFile.GetPath(_folder);
			SoftphoneSettingsFile.Write(path,CreateSettings());
			SoftphoneSettingsReadResult readResult=SoftphoneSettingsFile.Read(path);
			Assert.IsFalse(readResult.IsRefused,readResult.Problem);
			SoftphoneSettings settings=readResult.Settings;
			Assert.IsTrue(settings.IsEnabled);
			Assert.AreEqual("pbx.example.com",settings.Server);
			Assert.AreEqual(5061,settings.Port);
			Assert.AreEqual(SipTransportKind.Tls,settings.Transport);
			Assert.AreEqual("frontdesk01",settings.UserName);
			Assert.IsTrue(settings.VerifyServerCertificate);
			Assert.IsTrue(settings.TryGetPassword(out string password));
			Assert.AreEqual(Password,password);
		}

		[TestMethod]
		public void Password_NeverInPlainTextInTheFile() {
			string path=SoftphoneSettingsFile.GetPath(_folder);
			SoftphoneSettingsFile.Write(path,CreateSettings());
			byte[] arrayFile=File.ReadAllBytes(path);
			string text=Encoding.UTF8.GetString(arrayFile);
			Assert.IsFalse(text.Contains(Password),"the password is in the file in plain text");
			Assert.IsFalse(Encoding.Unicode.GetString(arrayFile).Contains(Password),"the password is in the file as UTF-16");
			Assert.IsFalse(text.Contains(Convert.ToBase64String(Encoding.UTF8.GetBytes(Password))),"the password is in the file as Base64");
			StringAssert.Contains(text,"<PasswordDpapi>"+MachineSecret.Prefix);
		}

		[TestMethod]
		public void PasswordOfAnotherComputer_DoesNotDecrypt() {
			//A DPAPI blob made with other entropy stands in for one made on another computer: it does not decrypt here.
			byte[] arrayOther=ProtectedData.Protect(Encoding.UTF8.GetBytes(Password),Encoding.ASCII.GetBytes("another computer"),DataProtectionScope.LocalMachine);
			SoftphoneSettings settings=CreateSettings();
			settings.PasswordProtected=MachineSecret.Prefix+Convert.ToBase64String(arrayOther);
			Assert.IsFalse(settings.TryGetPassword(out string password));
			Assert.AreEqual("",password);
		}

		[TestMethod]
		public void PlainTextPassword_InTheFile_IsRefused() {
			string path=WriteRaw("<Softphone><Enabled>true</Enabled><Server>pbx.example.com</Server><UserName>frontdesk01</UserName>"
				+"<PasswordDpapi>"+Password+"</PasswordDpapi></Softphone>");
			SoftphoneSettingsReadResult readResult=SoftphoneSettingsFile.Read(path);
			Assert.IsTrue(readResult.IsRefused);
			Assert.IsFalse(readResult.Settings.IsEnabled,"a refused file leaves the softphone off");
			Assert.IsFalse(readResult.Problem.Contains(Password),"the problem never repeats the value");
		}

		[TestMethod]
		public void Dtd_IsRefused() {
			string path=WriteRaw("<?xml version=\"1.0\"?><!DOCTYPE Softphone [<!ENTITY x \"pbx.example.com\">]><Softphone><Enabled>true</Enabled>"
				+"<Server>&x;</Server><UserName>frontdesk01</UserName></Softphone>");
			SoftphoneSettingsReadResult readResult=SoftphoneSettingsFile.Read(path);
			Assert.IsTrue(readResult.IsRefused);
			Assert.IsFalse(readResult.Settings.IsEnabled);
		}

		[TestMethod]
		public void OversizedFile_IsRefused() {
			string path=WriteRaw("<Softphone><Enabled>false</Enabled><!-- "+new string('x',SoftphoneSettingsFile.MaxFileBytes)+" --></Softphone>");
			SoftphoneSettingsReadResult readResult=SoftphoneSettingsFile.Read(path);
			Assert.IsTrue(readResult.IsRefused);
		}

		[TestMethod]
		public void BadValues_AreRefusedWhole() {
			string[] arrayBodies={
				"<Enabled>true</Enabled><Server>pbx.example.com\r\nVia: evil</Server><UserName>frontdesk01</UserName>",
				"<Enabled>true</Enabled><Server>pbx example.com</Server><UserName>frontdesk01</UserName>",
				"<Enabled>true</Enabled><Server>pbx.example.com</Server><UserName>front desk</UserName>",
				"<Enabled>true</Enabled><Server>pbx.example.com</Server><UserName>frontdesk01</UserName><Port>70000</Port>",
				"<Enabled>true</Enabled><Server>pbx.example.com</Server><UserName>frontdesk01</UserName><Port>-1</Port>",
				"<Enabled>true</Enabled><Server>pbx.example.com</Server><UserName>frontdesk01</UserName><Transport>SCTP</Transport>",
				"<Enabled>yes please</Enabled><Server>pbx.example.com</Server><UserName>frontdesk01</UserName>",
				"<Enabled>true</Enabled><Server></Server><UserName>frontdesk01</UserName>",
				"<Enabled>false</Enabled><Server>pbx.example.com;transport=udp</Server><UserName>frontdesk01</UserName>",
			};
			foreach(string body in arrayBodies) {
				SoftphoneSettingsReadResult readResult=SoftphoneSettingsFile.Read(WriteRaw("<Softphone>"+body+"</Softphone>"));
				Assert.IsTrue(readResult.IsRefused,"not refused: "+body);
				Assert.IsFalse(readResult.Settings.IsEnabled,"refused but on: "+body);
			}
		}

		///<summary>SRTP is a setting, Off by default (owner, 2027-01-01, docs/decisions/owner-questions.md). A file written before the setting
		///existed keeps Optional, so a workstation over TLS does not lose its encryption; a stored choice stays. Optional reaches the library over
		///TLS only (PJSIP refuses every call otherwise), Mandatory over any transport.</summary>
		[TestMethod]
		public void Srtp_OffByDefault_RoundTrip_AndTheEngineOptions() {
			Assert.AreEqual(SipSrtpMode.Off,new SoftphoneSettings().SrtpMode);
			Assert.AreEqual(SipSrtpMode.Off,SoftphoneSettingsFile.Read(Path.Combine(_folder,"no-such-file.xml")).Settings.SrtpMode,"a new workstation");
			SoftphoneSettingsReadResult readResult=SoftphoneSettingsFile.Read(WriteRaw("<Softphone><Enabled>true</Enabled><Server>pbx.example.com</Server>"
				+"<UserName>frontdesk01</UserName></Softphone>"));
			Assert.AreEqual(SipSrtpMode.Optional,readResult.Settings.SrtpMode,"a file without the setting");
			foreach(SipSrtpMode srtpMode in new[] { SipSrtpMode.Off,SipSrtpMode.Optional,SipSrtpMode.Mandatory }) {
				SoftphoneSettings settings=CreateSettings();
				settings.SrtpMode=srtpMode;
				string path=SoftphoneSettingsFile.GetPath(_folder);
				SoftphoneSettingsFile.Write(path,settings);
				Assert.AreEqual(srtpMode,SoftphoneSettingsFile.Read(path).Settings.SrtpMode);
				foreach(SipTransportKind transport in new[] { SipTransportKind.Tls,SipTransportKind.Tcp,SipTransportKind.Udp }) {
					settings.Transport=transport;
					SoftphoneEngineOptions options=SoftphoneEngineOptions.FromSettings(settings,Password);
					bool isOff=srtpMode==SipSrtpMode.Optional && transport!=SipTransportKind.Tls;
					Assert.AreEqual(isOff ? SipSrtpMode.Off : srtpMode,options.SrtpMode,srtpMode+" over "+transport);
					Assert.AreEqual(srtpMode!=SipSrtpMode.Mandatory,options.IsSecureSignaling);
				}
				Assert.AreEqual(srtpMode,settings.SrtpMode,"the setting itself stays as chosen");
			}
			Assert.IsTrue(SoftphoneSettingsFile.Read(WriteRaw("<Softphone><Enabled>true</Enabled><Server>pbx.example.com</Server>"
				+"<UserName>frontdesk01</UserName><Srtp>Sometimes</Srtp></Softphone>")).IsRefused);
		}

		[TestMethod]
		public void OtherRoot_IsRefused() {
			SoftphoneSettingsReadResult readResult=SoftphoneSettingsFile.Read(WriteRaw("<ConnectionSettings><Enabled>true</Enabled></ConnectionSettings>"));
			Assert.IsTrue(readResult.IsRefused);
		}

		[TestMethod]
		public void PortMissing_TakesTheTransportsDefault() {
			SoftphoneSettingsReadResult readResult=SoftphoneSettingsFile.Read(WriteRaw("<Softphone><Enabled>true</Enabled><Server>10.0.0.5</Server>"
				+"<Transport>UDP</Transport><UserName>frontdesk01</UserName></Softphone>"));
			Assert.IsFalse(readResult.IsRefused,readResult.Problem);
			Assert.AreEqual(5060,readResult.Settings.Port);
			Assert.AreEqual(SipTransportKind.Udp,readResult.Settings.Transport);
		}

		[TestMethod]
		public void Write_RefusesBadValues() {
			SoftphoneSettings settings=CreateSettings();
			settings.Server="pbx.example.com>";
			Assert.ThrowsExactly<ArgumentException>(() => SoftphoneSettingsFile.Write(SoftphoneSettingsFile.GetPath(_folder),settings));
			Assert.IsFalse(File.Exists(SoftphoneSettingsFile.GetPath(_folder)));
		}

		[TestMethod]
		public void Validation_ServerAndUser() {
			Assert.IsTrue(SoftphoneSettings.IsValidServer("pbx.example.com"));
			Assert.IsTrue(SoftphoneSettings.IsValidServer("192.0.2.10"));
			Assert.IsTrue(SoftphoneSettings.IsValidServer("2001:db8::10"));
			Assert.IsFalse(SoftphoneSettings.IsValidServer("[2001:db8::10]"));
			Assert.IsFalse(SoftphoneSettings.IsValidServer("pbx.example.com:5060"));
			Assert.IsFalse(SoftphoneSettings.IsValidServer("-pbx.example.com"));
			Assert.IsFalse(SoftphoneSettings.IsValidServer("pbx..example.com"));
			Assert.IsFalse(SoftphoneSettings.IsValidServer(""));
			Assert.IsTrue(SoftphoneSettings.IsValidUser("frontdesk01"));
			Assert.IsTrue(SoftphoneSettings.IsValidUser("5550101"));
			Assert.IsFalse(SoftphoneSettings.IsValidUser("front@desk"));
			Assert.IsFalse(SoftphoneSettings.IsValidUser("front\"desk"));
			Assert.IsFalse(SoftphoneSettings.IsValidUser(new string('a',65)));
			Assert.IsTrue(SoftphoneSettings.IsValidPassword("a b!c"));
			Assert.IsFalse(SoftphoneSettings.IsValidPassword("a\r\nb"));
		}

		[TestMethod]
		public void AudioSettings_RoundTrip_AndFindByName() {
			string path=Path.Combine(_folder,"sub",SoftphoneAudioSettings.FileName);
			new SoftphoneAudioSettings { MicrophoneName="Headset Microphone (Example)",SpeakerName="Headset Earphone (Example)" }.Write(path);
			SoftphoneAudioSettings audioSettings=SoftphoneAudioSettings.Read(path,out string problem);
			Assert.AreEqual("",problem);
			Assert.AreEqual("Headset Microphone (Example)",audioSettings.MicrophoneName);
			SoftphoneAudioDevice[] arrayDevices={
				new SoftphoneAudioDevice(0,"Speakers (Example)",0,2),
				new SoftphoneAudioDevice(1,"Headset Microphone (Example)",1,0),
				new SoftphoneAudioDevice(2,"Headset Earphone (Example)",0,2),
			};
			Assert.AreEqual(1,SoftphoneAudioSettings.FindIndex(arrayDevices,audioSettings.MicrophoneName,isInput:true));
			Assert.AreEqual(2,SoftphoneAudioSettings.FindIndex(arrayDevices,audioSettings.SpeakerName,isInput:false));
			Assert.AreEqual(-1,SoftphoneAudioSettings.FindIndex(arrayDevices,"Unplugged headset",isInput:true),"a missing device is the Windows default");
			Assert.AreEqual(-1,SoftphoneAudioSettings.FindIndex(arrayDevices,"Speakers (Example)",isInput:true),"a speaker does not record");
		}

		private string WriteRaw(string xml) {
			string path=Path.Combine(_folder,Guid.NewGuid().ToString("N")+".xml");
			File.WriteAllText(path,xml,new UTF8Encoding(false));
			return path;
		}
	}
}
