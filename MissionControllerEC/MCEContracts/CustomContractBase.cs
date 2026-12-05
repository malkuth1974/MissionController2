using System;
using System.Linq;
using Contracts;
using Contracts.Agents;
using KSP.UI.Screens;

namespace MissionControllerEC.MCEContracts
{
    /// <summary>
    /// Shared base class for all MCE Custom Builder contracts.
    /// Centralizes boilerplate checks (scene, duplicate guard, tech unlock, pending flag cleanup,
    /// payout multiplier lookup, and offer notifications) so adding new custom contracts requires
    /// minimal code.
    /// </summary>
    public abstract class CustomContractBase : Contract
    {
        /// <summary>
        /// Tech node required for this contract to qualify in R&amp;D Career mode.
        /// Override to customize; return null or empty to skip tech gating.
        /// </summary>
        protected virtual string RequiredTechNode => "start";

        /// <summary>
        /// When false (default), prevents more than one Offered/Active instance of this contract type.
        /// </summary>
        protected virtual bool AllowMultipleInstances => false;

        /// <summary>
        /// Reads the legacy pending submission flag for backward compatibility with older saves.
        /// </summary>
        protected virtual bool LegacyPendingFlag
        {
            get => false;
            set { }
        }

        /// <summary>
        /// Human-readable title displayed in offer/status notifications.
        /// </summary>
        protected virtual string NotificationTitle => GetTitle();

        /// <summary>
        /// Temporarily suppresses the "offered in Mission Control" mail when accepting immediately.
        /// </summary>
        internal bool SuppressOfferedNotification { get; set; }

        /// <summary>
        /// Assigns the sponsoring agency chosen for a custom contract bid.
        /// </summary>
        internal void SetSponsorAgent(Agent sponsor)
        {
            if (sponsor != null)
                this.agent = sponsor;
        }

        /// <summary>
        /// Sets the contract's prestige tier without altering already-normalized reward values.
        /// </summary>
        internal void SetBidPrestige(ContractPrestige tier)
        {
            this.prestige = tier;
        }

        /// <summary>
        /// Runs the shared custom-contract eligibility checks before calling <see cref="GenerateCustom"/>.
        /// </summary>
        protected sealed override bool Generate()
        {
            if (HighLogic.LoadedSceneIsFlight || ContractSystem.Instance == null)
                return false;

            if (!AllowMultipleInstances && GetCurrentInstanceCount() >= 1)
                return false;

            if (!CustomContractRegistry.IsGenerationAllowed(GetType(), LegacyPendingFlag))
                return false;

            return GenerateCustom();
        }

        /// <summary>
        /// Implements parameter setup and base rewards for a specific custom contract type.
        /// </summary>
        protected abstract bool GenerateCustom();

        public override bool CanBeCancelled() => true;

        public override bool CanBeDeclined() => true;

        // MC3-REVIEW: (Lesson Learned / Dev Find) Ensure all custom contracts complete when every
        // non-optional parameter is Complete, even if stock KSP's ParameterStateChange event missed it.
        protected override void OnUpdate()
        {
            base.OnUpdate();
            Tools.TryCompleteIfAllNonOptionalParametersComplete(this);
        }

        public override bool MeetRequirements()
        {
            // Bug Fix & Lesson: Found that stripping custom contract types from ContractSystem (or returning false here)
            // caused active custom contracts to vanish across scene loads. Keep types registered, allow Active/Offered
            // contracts to persist, and gate new offers via CustomContractRegistry.IsGenerationAllowed().
            if (ContractState == State.Active || ContractState == State.Offered)
                return true;

            if (!CustomContractRegistry.IsGenerationAllowed(GetType(), LegacyPendingFlag))
                return false;

            string techId = RequiredTechNode;
            if (string.IsNullOrEmpty(techId) || ResearchAndDevelopment.Instance == null)
                return true;

            return ResearchAndDevelopment.GetTechnologyState(techId) == RDTech.State.Available;
        }

        protected override void OnOffered()
        {
            if (SuppressOfferedNotification || MessageSystem.Instance == null)
                return;

            string sponsor = agent != null && !string.IsNullOrEmpty(agent.Title)
                ? agent.Title
                : (agent != null ? agent.Name : "Finance Committee");

            string body = string.Format(
                "Sponsor \"{0}\" has placed custom contract \"{1}\" into Mission Control for review.",
                sponsor,
                NotificationTitle);

            MessageSystem.Instance.AddMessage(new MessageSystem.Message(
                "Custom Contract Offered",
                body,
                MessageSystemButton.MessageButtonColor.BLUE,
                MessageSystemButton.ButtonIcons.ALERT));
        }

        protected override void OnAccepted()
        {
            LegacyPendingFlag = false;
            OnCustomAccepted();
        }

        /// <summary>
        /// Optional hook invoked after clearing the pending flag when a custom contract is accepted.
        /// </summary>
        protected virtual void OnCustomAccepted()
        {
        }

        protected override string MessageCompleted()
        {
            LegacyPendingFlag = false;
            return GetCustomCompletedMessage();
        }

        protected virtual string GetCustomCompletedMessage()
        {
            return base.MessageCompleted();
        }

        protected static float GetPayoutMultiplier()
        {
            MCE_IntergratedSettings3 s3 = HighLogic.CurrentGame?.Parameters?.CustomParams<MCE_IntergratedSettings3>();
            return s3 != null ? s3.MCEContractPayoutMult : 1f;
        }

        protected int GetCurrentInstanceCount()
        {
            if (ContractSystem.Instance == null || ContractSystem.Instance.Contracts == null)
                return 0;

            Type selfType = GetType();
            return ContractSystem.Instance.Contracts.Count(c =>
                c != null &&
                c.GetType() == selfType &&
                (c.ContractState == State.Offered || c.ContractState == State.Active));
        }

        protected int GetCompletedInstanceCount()
        {
            if (ContractSystem.Instance == null || ContractSystem.Instance.ContractsFinished == null)
                return 0;

            Type selfType = GetType();
            return ContractSystem.Instance.ContractsFinished.Count(c =>
                c != null &&
                c.GetType() == selfType &&
                c.ContractState == State.Completed);
        }
    }
}
