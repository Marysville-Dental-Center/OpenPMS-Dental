// This file is part of the open source dental practice management software derived from Open Dental.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Globalization;

namespace ImagingCapture.Session {
	///<summary>The capture session's own texts for the indicator area (design 7.5, 7.12), apart from those CaptureEndText already has for how
	///an open or an enable ended. No device or vendor names: "sensor software" is the role of the source's own window.</summary>
	public static class CaptureSessionText {
		public const string Opening="Opening the sensor software";
		///<summary>After the notice that the gated capture settings are not verified (design 9.3): the session is off, so Mount/Acquire goes on
		///the legacy way.</summary>
		public const string LegacyLoopInstead="Mount/Acquire runs the older way this time.";
		public const string Starting="Starting the sensor software";
		///<summary>Design 7.5, after a successful MSG_ENABLEDS. Never "armed": the fork does not know that.</summary>
		public const string WaitingForExposure="Sensor software open, waiting for exposure";
		public const string Receiving="Receiving the image";
		///<summary>Device events (twain-contract 1.3, [Device.N] DeviceEvents=1): what the sensor software itself reports, never the fork's
		///own inference (design 7.5).</summary>
		public const string SensorReady="Sensor ready, waiting for exposure";
		public const string ExposureCaptured="Exposure captured, receiving the image";
		public const string SensorOffline="The sensor software reports the sensor offline. Check its cable. Images already saved are kept.";
		public const string SensorRemoved="The sensor was unplugged. Plug it in again. Images already saved are kept.";
		public const string Stopping="Stopping the sensor software";
		public const string WaitingForSource="Waiting for the sensor software to finish";
		public const string Disabled="Disabled.";
		///<summary>Design 7.12 "Extra images in single mode".</summary>
		public const string ExtraImages="The sensor software sent more images than expected; they are in unassigned captures.";
		///<summary>After "Saved to ..." for an image whose rows did not all arrive.</summary>
		public const string SavedIncomplete="; the image is incomplete";
		///<summary>Design 7.12 "Save fails": the red strip starts with this.</summary>
		///<summary>MA-ROUTE-IMAGES: the OpenPMS API could not be reached; the image is on this computer and is saved by itself.</summary>
		public const string WaitingToBeSaved="Waiting to be saved";
		public const string WaitingNotice="The server cannot be reached. The images are kept on this computer and are saved by themselves when it is back; the series can go on. "
			+"Please stay signed in on this computer until then.";
		public const string WaitingReason="The server could not be reached. The image is saved by itself while who took it is signed in on this computer.";
		public const string WaitingRefused="An X-ray that waited could not be saved, and is in unassigned captures on this computer.";
		public const string StillWaiting="it is still waiting to be saved on this computer. Try again when it is saved.";
		public const string CouldNotSavePrefix="Could not save: ";
		///<summary>The quarantine reason of an image that arrives while the session is paused after a failed save.</summary>
		public const string PausedAfterSaveFailure="The session was paused after a failed save; the image was not placed.";
		///<summary>The indicator while a continuous enable that could not be disabled (no safe disable in effect) still runs after a failed save
		///(design 7.12 "Paused (disabled)"): exposures now are not placed.</summary>
		public const string PausedAfterSaveFailureIndicator="Paused after a failed save: exposures go to unassigned captures. Press End or Disable, then Re-enable.";
		///<summary>The notice for an image quarantined because the session is paused after a failed save.</summary>
		public const string PausedAfterSaveFailureNotice="An image arrived while the session was paused after a failed save; it is in unassigned captures.";
		public const string NotOpen="The sensor software is not open.";
		///<summary>Retry opened the source again after the library had closed it while it may still hold images: nothing is enabled until the
		///operator re-enables or asks for the undelivered images (followed by CaptureEndText.MayStillHoldImages).</summary>
		public const string OpenAgain="Sensor software open again.";
		///<summary>The library closed the source on its own while an enable ran (WM_QUIT on its worker).</summary>
		public const string SourceClosed="The sensor software was closed. Press Retry to open it again.";
		public const string ReadyStart="Check the patient, then press Start or hold the Confirm key.";
		public const string ReadyReEnable="Press Re-enable or hold the Confirm key to start the sensor software again.";
		public const string ReadyRetry="Press Retry when the problem is fixed.";
		public const string ReadyTakeAnother="Press Take another for one more image, or End.";
		public const string ReadyTakeSkipped="Every slot that was not skipped has an image. Press Take the skipped slots, or End.";

		///<summary>"Start X-rays for Pat Test", "Re-enable for Pat Test", "Retry", "Take another", "Take the skipped slots", or "".</summary>
		public static string GetStartText(CaptureStartKind startKind,string patientName) {
			switch(startKind) {
				case CaptureStartKind.Start: return "Start X-rays for "+patientName;
				case CaptureStartKind.ReEnable: return "Re-enable for "+patientName;
				case CaptureStartKind.Retry: return "Retry";
				case CaptureStartKind.TakeAnother: return "Take another";
				case CaptureStartKind.TakeSkipped: return "Take the skipped slots";
				default: return "";
			}
		}

		///<summary>The indicator while a continuous enable without safe disable still runs after an image of more than 8 bits came in a layout
		///that cannot be read (TwainCaptureStatus.LayoutUnusableText): every later exposure of the enable would be lost the same way.</summary>
		public static string GetLayoutUnusableContinuousText(string layoutUnusableText) {
			return "Image not received: "+(layoutUnusableText??"").Trim().TrimEnd('.')+". Do not expose again; end the series.";
		}

		///<summary>Design 7.6: the red bar.</summary>
		public static string GetPatientChangedText(string patientName) {
			return "Patient changed in the main window. This session is still for "+patientName+".";
		}

		///<summary>Design 7.6, with safe disable in effect: the session disables at once.</summary>
		public const string PatientChangedDisabling="The sensor software is being disabled. Images that arrive now go to unassigned captures.";

		///<summary>Design 7.6, without safe disable: the session starts no disable of its own and offers End; re-enabling needs the patient back.</summary>
		public static string GetPatientChangedOfferEnd(string patientName) {
			return "Images that arrive now go to unassigned captures. Press End to stop, or select "+patientName+" in the main window and re-enable "
				+"for "+patientName+" when the sensor software has finished.";
		}

		///<summary>An automatic enable (the next slot) after a patient change: only the deliberate Re-enable, with the patient check, goes on.</summary>
		public const string NotEnabledAfterPatientChange="Not enabled again after the patient change. Select the patient in the main window, then re-enable.";

		///<summary>Design 7.12 "Idle": "Sensor software closed after 10 minutes without an exposure."</summary>
		public static string GetIdleText(int minutes) {
			return "Sensor software closed after "+minutes.ToString(CultureInfo.InvariantCulture)+" "+(minutes==1 ? "minute" : "minutes")
				+" without an exposure.";
		}

		///<summary>Design 7.12 (W15): the button offered after a failed transfer, or after a stop that may have left images with the source.</summary>
		public const string RequestRedelivery="Request undelivered images again";
		public const string RedeliveryStarting="Asking the sensor software for the undelivered images";
		///<summary>A redelivery enable delivered images: each waits for the operator.</summary>
		public const string RedeliveredConfirm="The sensor software delivered images again. Check each one: place it, or put it in unassigned captures.";
		public const string RedeliveredConfirmFirst="Place or decline the redelivered images first.";
		public const string RedeliveryNothing="The sensor software delivered no images again.";

		///<summary>The question shown with a redelivered image (design 7.12): its acquiredAt and captureId, and where it would go.</summary>
		public static string GetRedeliveredText(string acquiredAtText,string captureId,string targetText,string patientName) {
			string text="Redelivered image, acquired "+acquiredAtText+", capture ID "+captureId+". The sensor software does not know the patient. ";
			if(string.IsNullOrEmpty(targetText)) {
				return text+"No slot is free for it: put it in unassigned captures.";
			}
			return text+"Place it in "+targetText+" only if it is "+patientName+"'s image.";
		}

		///<summary>The quarantine reason of a redelivered image that was not placed: "patient unknown", with its acquiredAt and captureId.</summary>
		public static string GetRedeliveredQuarantineReason(string why,string acquiredAtText,string captureId) {
			return "Redelivered image "+(why??"").Trim()+"; patient unknown (acquired "+acquiredAtText+", capture ID "+captureId+").";
		}

		///<summary>The notice once every slot has an image: the sensor stays ready and further X-rays are extras in the unmounted bar (owner,
		///2026-12-03, docs/specs/imaging-extra-xrays-in-layout.md).</summary>
		public const string MountFullExtras="Every slot is taken. Keep exposing: each X-ray is added as an extra in the unmounted bar. Press End when done.";
		///<summary>The notice once every slot that was not skipped has an image.</summary>
		public const string OnlySkippedLeftExtras="Every slot that was not skipped is taken. Keep exposing: each X-ray is added as an extra in the "
			+"unmounted bar; tap a skipped slot to take it, or press End when done.";

		///<summary>An extra X-ray's label and Document.Description: "Extra 1", "Extra 2", ... in the order taken.</summary>
		public static string GetExtraLabel(int number) {
			return "Extra "+number.ToString(System.Globalization.CultureInfo.InvariantCulture);
		}

		///<summary>The indicator's target for the next extra: "Extra 2 (unmounted bar)".</summary>
		public static string GetExtraTargetText(int number) {
			return GetExtraLabel(number)+" (unmounted bar)";
		}

		///<summary>Design 7.6: before a disable that is not safe (Cancel, End, Disable while the source is enabled without DisableIsSafe in
		///effect). The second press of the same command goes ahead.</summary>
		public static string GetUnsafeStopWarning(CaptureSessionAction action) {
			string command=action==CaptureSessionAction.End ? "End" : "Disable";
			return "If an exposure was just taken, wait until it appears before cancelling. Press "+command+" again to stop now.";
		}

		///<summary>Design 7.11: "Next image: slot 4, then slot 7", while an enable runs for another target than the one chosen.</summary>
		public static string GetNextImageText(string enableTargetText,string targetText) {
			return "Next image: "+enableTargetText+", then "+targetText;
		}

		///<summary>Design 7.11: "Next image: &lt;slot N+1&gt;, then retake &lt;slot N&gt;", while the enable for the next slot runs and the Retake
		///waits for it to deliver or end.</summary>
		public static string GetNextImageRetakeText(string enableTargetText,string retakeTargetText) {
			return "Next image: "+enableTargetText+", then retake "+retakeTargetText;
		}

		///<summary>Design 7.11, 9.1: the Description of a retaken document in its unmounted item, "Retake: Slot 3 (teeth 2,3)".</summary>
		public static string GetRetakeLabel(string slotLabel) {
			return "Retake: "+(slotLabel??"").Trim();
		}

		///<summary>After a Retake: where the rejected image went, and what is next.</summary>
		public static string GetRetakeNotice(string slotLabel) {
			string label=(slotLabel??"").Trim();
			return "The image of "+label+" is kept as an unmounted image, \""+GetRetakeLabel(label)+"\". The next image goes to "+label+".";
		}

		///<summary>FB-1: a filled slot tapped in the mini-map, chosen for Retake.</summary>
		public static string GetRetakeChosenNotice(string slotLabel) {
			string label=(slotLabel??"").Trim();
			return label+" is chosen: press Retake to take it again (its image is kept as an unmounted image). Tap it again to cancel.";
		}

		///<summary>FB-1: the session was opened from the Imaging module's Retake.</summary>
		public static string GetRetakeAtStartNotice(string slotLabel) {
			string label=(slotLabel??"").Trim();
			return "Retake of "+label+": Start moves its current image to an unmounted image and takes "+label+" again. Close without Start to keep it.";
		}

		///<summary>"Rotated to 90 degrees."</summary>
		public static string GetRotatedText(int degrees) {
			return "Rotated to "+degrees.ToString(CultureInfo.InvariantCulture)+" degrees.";
		}

		///<summary>After "Always rotate this slot": "Slot 3 of "FMX" now turns 90 degrees on acquire."</summary>
		public static string GetAlwaysRotateText(int itemOrder,string mountDefDescription,int degrees) {
			return "Slot "+itemOrder.ToString(CultureInfo.InvariantCulture)+" of \""+(mountDefDescription??"").Trim()+"\" now turns "
				+degrees.ToString(CultureInfo.InvariantCulture)+" degrees on acquire.";
		}

		public const string AlwaysRotateNotAuthorized="Not authorized for Setup: the slot's rotation on acquire was not changed.";

		///<summary>"Saved to slot 3 (teeth 2,3)" from MountPlacement.GetSlotLabel's "Slot 3 (teeth 2,3)".</summary>
		public static string GetSavedText(string slotLabel) {
			string label=slotLabel??"";
			if(label.StartsWith("Slot ",StringComparison.Ordinal)) {
				label="slot "+label.Substring(5);
			}
			return "Saved to "+label;
		}

		///<summary>IMG-DISP-2 (design 4.9): added to the saved text when a pair was stored.</summary>
		public const string SavedOriginalKept=" (16-bit original kept)";
		///<summary>IMG-DISP-2 (design 4.3): the session's one notice when the source's display image was refused.</summary>
		public static string GetDisplayRefusedNotice(string reason) {
			return "The sensor software's display image could not be used ("+(reason??"").Trim().TrimEnd('.')+"). X-rays of this session are stored as "
				+"16-bit only; see the capture log.";
		}

		public static string GetSavedSingleText(string toothNumbers) {
			string teeth=(toothNumbers??"").Trim();
			return teeth=="" ? "Saved as a single image" : "Saved as a single image (teeth "+teeth+")";
		}

		///<summary>The mount the session fills: "FMX 18, 10/31/2026".</summary>
		public static string GetMountText(string description,DateTime dateCreated) {
			return (description??"").Trim()+", "+dateCreated.ToShortDateString();
		}

		///<summary>Design 7.3 step 1: the explicit question for a mount dated before today.</summary>
		public static string GetOlderMountText(string description,DateTime dateCreated) {
			return "The mount \""+(description??"").Trim()+"\" is dated "+dateCreated.ToShortDateString()+", before today. Add today's X-rays to it?";
		}
	}
}
