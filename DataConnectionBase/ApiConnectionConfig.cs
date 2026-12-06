// The OpenPmsApi element of FreeDentalConfig.xml: the address of the practice's OpenPMS API server, beside the database connection
// (docs/specs/openpms-api-mode.md, sections 3.4 and 3.11). Package API-0.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Globalization;
using System.IO;
using System.Text;
using System.Xml;
using System.Xml.XPath;

namespace DataConnectionBase {
	///<summary>The OpenPmsApi element of FreeDentalConfig.xml, with its child Address: "host" or "host:port" of the OpenPMS API server (HTTPS, the base
	///path api/v1). No element, or an empty address, means the API is off. No secret is kept here: the API connection uses the database's client
	///certificate (ClientCertThumbprint) and the office CA (SslCa). The program reads it; the connection settings tool writes it (/apiaddress=), keeping
	///every other element of the file, because the program never rewrites the file of an installed program.</summary>
	public static class ApiConnectionConfig {
		public const string ELEMENT_OPEN_PMS_API="OpenPmsApi";
		public const string ELEMENT_ADDRESS="Address";
		///<summary>The port when the address names none.</summary>
		public const int DefaultPort=443;
		///<summary>The longest host name DNS allows.</summary>
		public const int MaxHostLength=253;

		#region The address
		///<summary>Why text cannot be an API address, or "" when it can; host (lower case) and port are set when it can. An address is a host name
		///(letters, digits, hyphens and dots, labels of at most 63 characters that neither start nor end with a hyphen) or an IPv4 address, with
		///an optional ":port" (1 to 65535). No scheme, path, user or IPv6 literal: the program always uses https://host:port/api/v1/.</summary>
		public static string GetAddressProblem(string text,out string host,out int port) {
			host="";
			port=DefaultPort;
			string value=(text??"").Trim();
			if(value=="") {
				return "The address is empty.";
			}
			if(value.Length>MaxHostLength+6) {
				return "The address is too long.";
			}
			if(value.Contains("://") || value.Contains("/") || value.Contains("@") || value.Contains("[")) {
				return "Type only the server's name and port, for example pms.example.com:8443 (no https:// and no path).";
			}
			string hostPart=value;
			int indexColon=value.IndexOf(':');
			if(indexColon>=0) {
				hostPart=value.Substring(0,indexColon);
				string portPart=value.Substring(indexColon+1);
				if(portPart.Length==0 || portPart.Length>5 || !IsDigits(portPart)
					|| !int.TryParse(portPart,NumberStyles.None,CultureInfo.InvariantCulture,out int portParsed) || portParsed<1 || portParsed>65535)
				{
					return "The port must be a number from 1 to 65535.";
				}
				port=portParsed;
			}
			if(hostPart.Length==0 || hostPart.Length>MaxHostLength) {
				return "The server's name is missing or too long.";
			}
			string[] arrayLabels=hostPart.Split('.');
			foreach(string label in arrayLabels) {
				if(label.Length==0 || label.Length>63) {
					return "The server's name is not a valid host name.";
				}
				if(label[0]=='-' || label[label.Length-1]=='-') {
					return "A part of the server's name may not start or end with a hyphen.";
				}
				foreach(char c in label) {
					bool isAllowed=(c>='a' && c<='z') || (c>='A' && c<='Z') || (c>='0' && c<='9') || c=='-';
					if(!isAllowed) {
						return "The server's name may contain only letters, digits, hyphens and dots.";
					}
				}
			}
			host=hostPart.ToLowerInvariant();
			return "";
		}

		///<summary>The address as it is stored: the host in lower case, and ":port" unless it is 443. Throws ArgumentException with the problem when text
		///is not an address.</summary>
		public static string Normalize(string text) {
			string problem=GetAddressProblem(text,out string host,out int port);
			if(problem!="") {
				throw new ArgumentException(problem,nameof(text));
			}
			return Format(host,port);
		}

		///<summary>The base URI every request is relative to: https://host:port/api/v1/ (API-0b: here for the connection settings tool's Test too).
		///</summary>
		public static Uri GetBaseUri(string host,int port) {
			return new Uri("https://"+host+":"+port.ToString(CultureInfo.InvariantCulture)+"/api/v1/",UriKind.Absolute);
		}

		///<summary>"host", or "host:port" when the port is not 443: as the address is stored and shown.</summary>
		public static string Format(string host,int port) {
			if(port==DefaultPort) {
				return host;
			}
			return host+":"+port.ToString(CultureInfo.InvariantCulture);
		}

		private static bool IsDigits(string text) {
			foreach(char c in text) {
				if(c<'0' || c>'9') {
					return false;
				}
			}
			return true;
		}
		#endregion The address

		#region Read
		///<summary>The address in the file's navigator (OpenPmsApi/Address at any depth), trimmed; "" when there is none.</summary>
		public static string ReadAddress(XPathNavigator xPathNavigator) {
			XPathNavigator xPathNavigatorAddress=xPathNavigator.SelectSingleNode("//"+ELEMENT_OPEN_PMS_API+"/"+ELEMENT_ADDRESS);
			if(xPathNavigatorAddress==null) {
				return "";
			}
			return (xPathNavigatorAddress.Value??"").Trim();
		}

		///<summary>The address in FreeDentalConfig.xml at path; "" when the file or the element does not exist. The file is read without DTDs. Throws
		///XmlException (not XML) and IOException or UnauthorizedAccessException.</summary>
		public static string ReadAddressFromFile(string path) {
			if(!File.Exists(path)) {
				return "";
			}
			XmlDocument xmlDocument=LoadDocument(path);
			return ReadAddress(xmlDocument.CreateNavigator());
		}

		private static XmlDocument LoadDocument(string path) {
			XmlReaderSettings xmlReaderSettings=new XmlReaderSettings();
			xmlReaderSettings.DtdProcessing=DtdProcessing.Prohibit;
			xmlReaderSettings.XmlResolver=null;
			XmlDocument xmlDocument=new XmlDocument();
			xmlDocument.XmlResolver=null;
			using(XmlReader xmlReader=XmlReader.Create(path,xmlReaderSettings)) {
				xmlDocument.Load(xmlReader);
			}
			return xmlDocument;
		}
		#endregion Read

		#region Write
		///<summary>Sets the address in xmlDocument: the OpenPmsApi element under the root (created, with a ConnectionSettings root when the document has
		///none), its Address child set; an empty address removes the element. Every other element is kept. Throws ArgumentException for an address
		///that is not one (GetAddressProblem).</summary>
		public static void WriteTo(XmlDocument xmlDocument,string address) {
			string addressNormal=string.IsNullOrWhiteSpace(address) ? "" : Normalize(address);
			XmlElement xmlElementRoot=xmlDocument.DocumentElement;
			if(xmlElementRoot==null) {
				xmlElementRoot=xmlDocument.CreateElement("ConnectionSettings");
				xmlDocument.AppendChild(xmlElementRoot);
			}
			XmlNode xmlNodeApi=xmlElementRoot.SelectSingleNode("//"+ELEMENT_OPEN_PMS_API);
			if(addressNormal=="") {
				if(xmlNodeApi!=null) {
					xmlNodeApi.ParentNode.RemoveChild(xmlNodeApi);
				}
				return;
			}
			if(xmlNodeApi==null) {
				xmlNodeApi=xmlDocument.CreateElement(ELEMENT_OPEN_PMS_API);
				xmlElementRoot.AppendChild(xmlNodeApi);
			}
			XmlNode xmlNodeAddress=xmlNodeApi.SelectSingleNode(ELEMENT_ADDRESS);
			if(xmlNodeAddress==null) {
				xmlNodeAddress=xmlDocument.CreateElement(ELEMENT_ADDRESS);
				xmlNodeApi.AppendChild(xmlNodeAddress);
			}
			xmlNodeAddress.InnerText=addressNormal;
		}

		///<summary>Sets the address in FreeDentalConfig.xml at path, keeping the rest of the file (a new file when there is none or it is empty); "" turns
		///the API off. Writes a temporary file next to it and replaces the old one, so a failure never leaves half a file. Throws ArgumentException (not
		///an address), XmlException (the existing file is not XML; it is left as it is), IOException or UnauthorizedAccessException.</summary>
		public static void SaveAddress(string path,string address) {
			XmlDocument xmlDocument=new XmlDocument();
			xmlDocument.XmlResolver=null;
			if(File.Exists(path) && new FileInfo(path).Length>0) {
				xmlDocument=LoadDocument(path);
			}
			WriteTo(xmlDocument,address);
			XmlWriterSettings xmlWriterSettings=new XmlWriterSettings();
			xmlWriterSettings.Indent=true;
			xmlWriterSettings.IndentChars="    ";
			xmlWriterSettings.Encoding=new UTF8Encoding(false);
			string pathTemp=path+".new";
			using(XmlWriter xmlWriter=XmlWriter.Create(pathTemp,xmlWriterSettings)) {
				xmlDocument.Save(xmlWriter);
			}
			if(File.Exists(path)) {
				File.Replace(pathTemp,path,null);
			}
			else {
				File.Move(pathTemp,path);
			}
		}
		#endregion Write
	}
}
