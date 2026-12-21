namespace Pot.RazorComponents.Models;

public enum EmailType
{
    Signup,
    ChangePassword,
    Invitation,
    PendingApproval,
    ApprovalAccepted,
    ApprovalRejected,
    BudgetReminder,
    UserDeleted,
    SiteDeleted,
    PasswordSet,
    InvitationExpired
}