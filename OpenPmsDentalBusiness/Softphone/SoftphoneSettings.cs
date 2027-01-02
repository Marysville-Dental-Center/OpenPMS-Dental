// This workstation's softphone settings (docs/specs/crm.md, section 4.1.4): softphone.xml in the program folder, beside
// FreeDentalConfig.xml, this workstation's SIP device and its password protected with DPAPI for the computer (CodeBase.MachineSecret, the database
// connection's helper); and each user's audio devices, softphone-audio.xml in %LOCALAPPDATA%\OpenPMS-Dental.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Xml;
using System.Xml.Linq;
using CodeBase;

namespace OpenPmsDentalBusiness.Softphone {
	///<summary>The softphone's settings of this workstation. Off by default. The password is kept only protected (PasswordProtected, "dpapi1$...").
	///</summary>
	public sealed class SoftphoneSettings {
		public const int MaxServerLength=253;
		public const int MaxUserLength=64;
		public const int MaxPasswordLength=128;
		public const int DefaultPortTls=5061;
		public const int DefaultPortPlain=5060;

		public bool IsEnabled { get; set; }
		///<summary>The phone system: a host name or an IP address (IPv6 without brackets).</summary>
		public string Server { get; set; }="";
		public int Port { get; set; }=DefaultPortTls;
		public SipTransportKind Transport { get; set; }=SipTransportKind.Tls;
		public string UserName { get; set; }="";
		///<summary>MachineSecret.Protect of the password ("" for none). Never the password itself.</summary>
		public string PasswordProtected { get; set; }="";
		///<summary>TLS: check the phone system's certificate and name against the Windows certificate store.</summary>
		public bool VerifyServerCertificate { get; set; }=true;
		///<summary>Encrypted media (SRTP, keys in the SDP). Off by default (owner, 2027-01-01): never offered. Optional: offered over TLS, plain RTP
		///taken when the other side has no SRTP; over TCP and UDP the same as Off (SoftphoneEngineOptions.FromSettings). Mandatory refuses a call
		///without it (a phone system that offers plain RTP gets 488).</summary>
		public SipSrtpMode SrtpMode { get; set; }=SipSrtpMode.Off;

		public static int GetDefaultPort(SipTransportKind transport) {
			return transport==SipTransportKind.Tls ? DefaultPortTls : DefaultPortPlain;
		}

		public SoftphoneSettings Copy() {
			return (SoftphoneSettings)MemberwiseClone();
		}

		///<summary>Protects password for this computer and keeps only that. Null or "" clears it. Throws CryptographicException (without the
		///password in its message) when DPAPI fails.</summary>
		public void SetPassword(string? password) {
			PasswordProtected=MachineSecret.Protect(password??"");
		}

		///<summary>The password, or false when the stored one does not decrypt on this computer (a file from another computer).</summary>
		public bool TryGetPassword(out string password) {
			return MachineSecret.TryUnprotect(PasswordProtected,out password);
		}

		public bool HasPassword => !string.IsNullOrEmpty(PasswordProtected);

		///<summary>What is wrong with the settings for a softphone that is on (nothing is checked but the values when it is off); empty when
		///nothing.</summary>
		public List<string> GetProblems() {
			List<string> listProblems=new List<string>();
			if(!IsValidServer(Server)) {
				listProblems.Add(string.IsNullOrEmpty(Server) ? "The SIP server is missing." : "The SIP server is not a host name or an IP address.");
			}
			if(Port<1 || Port>65535) {
				listProblems.Add("The port must be from 1 to 65535.");
			}
			if(!Enum.IsDefined(typeof(SipTransportKind),Transport)) {
				listProblems.Add("The transport is not TLS, TCP or UDP.");
			}
			if(!IsValidUser(UserName)) {
				listProblems.Add(string.IsNullOrEmpty(UserName) ? "The user name is missing." : "The user name has characters a SIP user name cannot have.");
			}
			if(!string.IsNullOrEmpty(PasswordProtected) && !MachineSecret.IsProtected(PasswordProtected)) {
				listProblems.Add("The stored password is not protected for this computer.");
			}
			if(!IsEnabled && listProblems.Count>0 && string.IsNullOrEmpty(Server) && string.IsNullOrEmpty(UserName)) {
				listProblems.Clear();//off and empty is the default
			}
			return listProblems;
		}

		///<summary>A host name (letters, digits, hyphens, dots), an IPv4 address or an IPv6 address.</summary>
		public static bool IsValidServer(string? server) {
			if(string.IsNullOrEmpty(server) || server.Length>MaxServerLength) {
				return false;
			}
			if(server.Contains(":")) {
				return System.Net.IPAddress.TryParse(server,out System.Net.IPAddress? address)
					&& address.AddressFamily==System.Net.Sockets.AddressFamily.InterNetworkV6 && server.All(x => Uri.IsHexDigit(x) || x==':' || x=='.');
			}
			foreach(string label in server.Split('.')) {
				if(label.Length==0 || label.Length>63 || label.StartsWith("-",StringComparison.Ordinal) || label.EndsWith("-",StringComparison.Ordinal)) {
					return false;
				}
				if(!label.All(x => x>='a' && x<='z' || x>='A' && x<='Z' || x>='0' && x<='9' || x=='-')) {
					return false;
				}
			}
			return true;
		}

		///<summary>A SIP user name: letters, digits and - _ . ! ~ * ' + = $ &amp;, at most 64.</summary>
		public static bool IsValidUser(string? user) {
			if(string.IsNullOrEmpty(user) || user.Length>MaxUserLength) {
				return false;
			}
			return user.All(x => x>='a' && x<='z' || x>='A' && x<='Z' || x>='0' && x<='9' || "-_.!~*'+=$&".IndexOf(x)>=0);
		}

		///<summary>A password: at most 128 characters, no control character.</summary>
		public static bool IsValidPassword(string? password) {
			return password!=null && password.Length<=MaxPasswordLength && !password.Any(char.IsControl);
		}
	}

	///<summary>The result of reading a settings file: the settings, or the reason the file was refused (then Settings is the default: off).
	///</summary>
	public sealed class SoftphoneSettingsReadResult {
		public SoftphoneSettings Settings { get; }
		///<summary>"" when the file was read (or there is none).</summary>
		public string Problem { get; }
		public bool IsFileFound { get; }

		public SoftphoneSettingsReadResult(SoftphoneSettings settings,string problem,bool isFileFound) {
			Settings=settings;
			Problem=problem??"";
			IsFileFound=isFileFound;
		}

		public bool IsRefused => Problem!="";
	}

	///<summary>Reads and writes softphone.xml. The file is untrusted input: at most 16 KB, no DTD, every value checked; a bad file is refused
	///whole (the softphone stays off).</summary>
	public static class SoftphoneSettingsFile {
		public const string FileName="softphone.xml";
		public const int MaxFileBytes=16*1024;
		private const string ROOT="Softphone";

		///<summary>softphone.xml in folder (the program folder, beside FreeDentalConfig.xml).</summary>
		public static string GetPath(string folder) {
			return Path.Combine(folder,FileName);
		}

		///<summary>softphone.xml beside the program.</summary>
		public static string GetDefaultPath() {
			return GetPath(AppContext.BaseDirectory);
		}

		public static SoftphoneSettingsReadResult Read(string path) {
			if(!File.Exists(path)) {
				return new SoftphoneSettingsReadResult(new SoftphoneSettings(),"",isFileFound:false);
			}
			XElement root;
			try {
				root=SoftphoneXml.Load(path,MaxFileBytes,ROOT);
			}
			catch(Exception ex) when(ex is IOException || ex is UnauthorizedAccessException || ex is XmlException || ex is InvalidDataException) {
				return Refuse("The softphone settings could not be read: "+ex.Message);
			}
			SoftphoneSettings settings=new SoftphoneSettings();
			string enabled=SoftphoneXml.Child(root,"Enabled");
			if(!TryParseBool(enabled,false,out bool isEnabled)) {
				return Refuse("Enabled is not true or false.");
			}
			settings.IsEnabled=isEnabled;
			settings.Server=SoftphoneXml.Child(root,"Server").Trim();
			string transport=SoftphoneXml.Child(root,"Transport").Trim();
			if(transport=="" || string.Equals(transport,"TLS",StringComparison.OrdinalIgnoreCase)) {
				settings.Transport=SipTransportKind.Tls;
			}
			else if(string.Equals(transport,"TCP",StringComparison.OrdinalIgnoreCase)) {
				settings.Transport=SipTransportKind.Tcp;
			}
			else if(string.Equals(transport,"UDP",StringComparison.OrdinalIgnoreCase)) {
				settings.Transport=SipTransportKind.Udp;
			}
			else {
				return Refuse("Transport is not TLS, TCP or UDP.");
			}
			string port=SoftphoneXml.Child(root,"Port").Trim();
			if(port=="") {
				settings.Port=SoftphoneSettings.GetDefaultPort(settings.Transport);
			}
			else if(!int.TryParse(port,NumberStyles.None,CultureInfo.InvariantCulture,out int portValue) || portValue<1 || portValue>65535) {
				return Refuse("Port is not a number from 1 to 65535.");
			}
			else {
				settings.Port=portValue;
			}
			settings.UserName=SoftphoneXml.Child(root,"UserName").Trim();
			settings.PasswordProtected=SoftphoneXml.Child(root,"PasswordDpapi").Trim();
			if(!TryParseBool(SoftphoneXml.Child(root,"VerifyServerCertificate"),true,out bool isVerify)) {
				return Refuse("VerifyServerCertificate is not true or false.");
			}
			settings.VerifyServerCertificate=isVerify;
			string srtp=SoftphoneXml.Child(root,"Srtp").Trim();
			//A file without the entry was written when Optional was the default: read as before, so a workstation over TLS keeps its encryption.
			if(srtp=="" || string.Equals(srtp,"Optional",StringComparison.OrdinalIgnoreCase)) {
				settings.SrtpMode=SipSrtpMode.Optional;
			}
			else if(string.Equals(srtp,"Off",StringComparison.OrdinalIgnoreCase)) {
				settings.SrtpMode=SipSrtpMode.Off;
			}
			else if(string.Equals(srtp,"Mandatory",StringComparison.OrdinalIgnoreCase)) {
				settings.SrtpMode=SipSrtpMode.Mandatory;
			}
			else {
				return Refuse("Srtp is not Optional, Off or Mandatory.");
			}
			List<string> listProblems=settings.GetProblems();
			if(settings.IsEnabled && listProblems.Count>0) {
				return Refuse(string.Join(" ",listProblems));
			}
			if(!settings.IsEnabled && (settings.Server!="" && !SoftphoneSettings.IsValidServer(settings.Server)
				|| settings.UserName!="" && !SoftphoneSettings.IsValidUser(settings.UserName)
				|| settings.PasswordProtected!="" && !MachineSecret.IsProtected(settings.PasswordProtected)))
			{
				return Refuse(string.Join(" ",listProblems));
			}
			return new SoftphoneSettingsReadResult(settings,"",isFileFound:true);
		}

		private static SoftphoneSettingsReadResult Refuse(string problem) {
			return new SoftphoneSettingsReadResult(new SoftphoneSettings(),problem,isFileFound:true);
		}

		private static bool TryParseBool(string text,bool valueDefault,out bool value) {
			text=text.Trim();
			if(text=="") {
				value=valueDefault;
				return true;
			}
			if(string.Equals(text,"true",StringComparison.OrdinalIgnoreCase) || text=="1") {
				value=true;
				return true;
			}
			if(string.Equals(text,"false",StringComparison.OrdinalIgnoreCase) || text=="0") {
				value=false;
				return true;
			}
			value=false;
			return false;
		}

		///<summary>Writes settings to path, replacing the file in one step. Throws ArgumentException when a value is bad (the message names it),
		///UnauthorizedAccessException when Windows refuses the write (an administrator-only program folder), IOException.</summary>
		public static void Write(string path,SoftphoneSettings settings) {
			List<string> listProblems=settings.GetProblems();
			if(settings.IsEnabled && listProblems.Count>0) {
				throw new ArgumentException(string.Join(" ",listProblems));
			}
			XElement root=new XElement(ROOT,
				new XComment(" This workstation's softphone (Setup > Manage > Softphone). The password is protected with DPAPI for this computer. "),
				new XElement("Enabled",settings.IsEnabled ? "true" : "false"),
				new XElement("Server",settings.Server),
				new XElement("Port",settings.Port.ToString(CultureInfo.InvariantCulture)),
				new XElement("Transport",settings.Transport==SipTransportKind.Tls ? "TLS" : settings.Transport==SipTransportKind.Tcp ? "TCP" : "UDP"),
				new XElement("UserName",settings.UserName),
				new XElement("PasswordDpapi",settings.PasswordProtected),
				new XElement("VerifyServerCertificate",settings.VerifyServerCertificate ? "true" : "false"),
				new XElement("Srtp",settings.SrtpMode.ToString()));
			SoftphoneXml.Save(path,root);
		}
	}

	///<summary>The audio devices one user chose for the softphone, by name (indexes change when a headset is plugged in). "" is the Windows
	///default.</summary>
	public sealed class SoftphoneAudioSettings {
		public const string FileName="softphone-audio.xml";
		public const int MaxNameLength=128;
		private const string ROOT="SoftphoneAudio";

		public string MicrophoneName { get; set; }="";
		public string SpeakerName { get; set; }="";

		///<summary>%LOCALAPPDATA%\OpenPMS-Dental\softphone-audio.xml.</summary>
		public static string GetDefaultPath() {
			return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),ProgramNames.LocalAppDataFolderName,FileName);
		}

		///<summary>The user's choice, or the defaults when there is no file or it cannot be used (reason in problem).</summary>
		public static SoftphoneAudioSettings Read(string path,out string problem) {
			problem="";
			SoftphoneAudioSettings settings=new SoftphoneAudioSettings();
			if(!File.Exists(path)) {
				return settings;
			}
			try {
				XElement root=SoftphoneXml.Load(path,SoftphoneSettingsFile.MaxFileBytes,ROOT);
				string microphone=SoftphoneXml.Child(root,"Microphone");
				string speaker=SoftphoneXml.Child(root,"Speaker");
				if(microphone.Length>MaxNameLength || speaker.Length>MaxNameLength || microphone.Any(char.IsControl) || speaker.Any(char.IsControl)) {
					problem="A device name is too long or has control characters.";
					return settings;
				}
				settings.MicrophoneName=microphone;
				settings.SpeakerName=speaker;
			}
			catch(Exception ex) when(ex is IOException || ex is UnauthorizedAccessException || ex is XmlException || ex is InvalidDataException) {
				problem="The audio settings could not be read: "+ex.Message;
			}
			return settings;
		}

		public void Write(string path) {
			string folder=Path.GetDirectoryName(path)??"";
			if(folder!="") {
				Directory.CreateDirectory(folder);
			}
			SoftphoneXml.Save(path,new XElement(ROOT,new XElement("Microphone",Cut(MicrophoneName)),new XElement("Speaker",Cut(SpeakerName))));
		}

		private static string Cut(string text) {
			return text.Length>MaxNameLength ? text.Substring(0,MaxNameLength) : text;
		}

		///<summary>The index of the device named name that records (isInput) or plays, or -1 (the Windows default) when there is none by that name.
		///</summary>
		public static int FindIndex(IReadOnlyList<SoftphoneAudioDevice> listDevices,string name,bool isInput) {
			if(string.IsNullOrEmpty(name)) {
				return -1;
			}
			SoftphoneAudioDevice? device=listDevices.FirstOrDefault(x => string.Equals(x.Name,name,StringComparison.Ordinal) && (isInput ? x.IsInput : x.IsOutput));
			return device==null ? -1 : device.Index;
		}
	}

	///<summary>The small XML files of the softphone, read as untrusted input.</summary>
	internal static class SoftphoneXml {
		///<summary>Throws InvalidDataException for a file over maxBytes or with another root, XmlException for bad XML or a DTD.</summary>
		public static XElement Load(string path,int maxBytes,string rootName) {
			FileInfo fileInfo=new FileInfo(path);
			if(fileInfo.Length>maxBytes) {
				throw new InvalidDataException("The file is larger than "+maxBytes.ToString(CultureInfo.InvariantCulture)+" bytes.");
			}
			XmlReaderSettings xmlReaderSettings=new XmlReaderSettings {
				DtdProcessing=DtdProcessing.Prohibit,
				XmlResolver=null,
				MaxCharactersInDocument=maxBytes,
				IgnoreComments=true,
				IgnoreProcessingInstructions=true,
			};
			using FileStream fileStream=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read);
			using XmlReader xmlReader=XmlReader.Create(fileStream,xmlReaderSettings);
			XDocument document=XDocument.Load(xmlReader);
			if(document.Root==null || document.Root.Name.LocalName!=rootName) {
				throw new InvalidDataException("The file's root element is not "+rootName+".");
			}
			return document.Root;
		}

		public static string Child(XElement root,string name) {
			XElement? element=root.Element(name);
			return element?.Value??"";
		}

		///<summary>Writes root to a temporary file beside path, then puts it in place.</summary>
		public static void Save(string path,XElement root) {
			string temp=path+".tmp";
			XmlWriterSettings xmlWriterSettings=new XmlWriterSettings { Encoding=new UTF8Encoding(false),Indent=true };
			using(FileStream fileStream=new FileStream(temp,FileMode.Create,FileAccess.Write,FileShare.None))
			using(XmlWriter xmlWriter=XmlWriter.Create(fileStream,xmlWriterSettings)) {
				new XDocument(new XDeclaration("1.0","utf-8",null),root).Save(xmlWriter);
			}
			File.Move(temp,path,overwrite:true);
		}
	}
}
