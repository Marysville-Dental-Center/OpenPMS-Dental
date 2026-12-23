using System;
using System.Diagnostics;
using System.IO;
using CodeBase;
using OpenPmsDentalBusiness;

namespace OpenPmsDentalBusiness.Eclaims {
	///<summary></summary>
	public class VyneDental {

		public static string ErrorMessage="";

		public VyneDental(){}

		///<summary>Returns true if the exe was launched, false otherwise.</summary>
		public static bool Launch(Clearinghouse clearinghouse,int batchNum,ClaimLaunchReport claimLaunchReport=null){//Called from Eclaims.cs. Clinic-level clearinghouse passed in.
			try{
				ODFileUtils.ProcessStart(clearinghouse.ClientProgram);
			}
			catch(Exception ex) {
				ErrorMessage=ex.Message;
				//LEGACY-SEND: the claims stay Waiting to Send, so their file must not go with the next start of the client program.
				ClaimExportFolder.RemoveFailed(clearinghouse.ExportPath,batchNum,claimLaunchReport??new ClaimLaunchReport());
				return false;
			}
			return true;
		}
	}
}
