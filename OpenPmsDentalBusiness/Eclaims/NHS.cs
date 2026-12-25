using System;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Text;
using System.Windows.Forms;
using System.Xml;
using System.Xml.Serialization;
using System.Xml.XPath;
using OpenPmsDentalBusiness;

namespace OpenPmsDentalBusiness.Eclaims {
	/// <summary>
	/// United Kindgdom National Health Service (NHS).
	/// </summary>
	public class NHS {

		///<summary></summary>
		public NHS() {

		}

		///<summary>The batch's file is all there is: nothing is started and nothing is asked.</summary>
		public static ClaimLaunchResult Launch(Clearinghouse clearinghouseClin,int batchNum) {//called from Eclaims.cs. Clinic-level clearinghouse passed in.
			return ClaimLaunchResult.Sent(ClaimHandedOver.FileWritten);
		}
	}
}
