using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Cryptography.X509Certificates;
using System.Security.Permissions;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Forms;
using System.Xml;
using System.Xml.Serialization;
using System.Xml.XPath;
using CodeBase;
using OpenPmsDentalBusiness;

namespace OpenPmsDentalBusiness.Eclaims {
	class EdsMedical {

		///<summary></summary>
		public EdsMedical(){
		}

		///<summary>Sends an X12 837 request (eclaim).</summary>
		public static ClaimLaunchResult Launch(Clearinghouse clearinghouseClin,string x837message,ClaimLaunchReport claimLaunchReport=null) {
			claimLaunchReport=claimLaunchReport??new ClaimLaunchReport();
			bool isOk=Launch(clearinghouseClin,x837message,claimLaunchReport,out string errorMessage);
			return ClaimLaunchResult.Of(isOk,claimLaunchReport.IsUnconfirmed,errorMessage);
		}

		private static bool Launch(Clearinghouse clearinghouseClin,string x837message,ClaimLaunchReport claimLaunchReport,out string errorMessage) {
			errorMessage="";
			try {
				string postDataXml="<?xml version=\"1.0\" encoding=\"us-ascii\"?>"
					+"<content>"
						+"<header>"
							+"<userId>"+clearinghouseClin.LoginID+"</userId>"
							+"<pass>"+clearinghouseClin.Password+"</pass>"
							+"<process>transmitMedicalClaim</process>"
							+"<version>1</version>"
						+"</header>"
						+"<body>"
							+"<type>EDI</type>"
							+"<data><![CDATA["+x837message.Replace("\r\n","").Replace("\n","")+"]]></data>"
						+"</body>"
					+"</content>";
				ASCIIEncoding encoding=new ASCIIEncoding();
				byte[] arrayXmlBytes=encoding.GetBytes(postDataXml);
				string responseXml;
				try {
					responseXml=ClaimHandOver.Post("https://web2.edsedi.com/eds/Transmit_Request","text/xml",arrayXmlBytes,isLengthSet:false);
				}
				catch(Exception ex) {
					claimLaunchReport.IsUnconfirmed=!ClaimHandOver.IsNotReached(ex);//LEGACY-SEND: EDS may have taken the claims before the answer was lost
					throw;
				}
				claimLaunchReport.IsUnconfirmed=true;//EDS took the message; what became of it is in the answer
				//Process the response
				XmlDocument xmlDoc=new XmlDocument();
				xmlDoc.LoadXml(responseXml);
				XmlNode nodeErrorCode=xmlDoc.SelectSingleNode(@"content/error");
				claimLaunchReport.IsUnconfirmed=false;
				if(nodeErrorCode!=null) {
					errorMessage="Error Code: "+nodeErrorCode.SelectSingleNode("code")?.InnerText+" - "+nodeErrorCode.SelectSingleNode("description")?.InnerText;
					return false;
				}
			}
			catch(Exception e) {
					errorMessage=e.Message;
					return false;
			}
			return true;
		}
	}
}
