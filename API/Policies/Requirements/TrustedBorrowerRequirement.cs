
using Microsoft.AspNetCore.Authorization;

namespace API.Policies.Requirements
{
    // Requirement on pelkkä merkintä siitä, mitä vaaditaan.
    // Varsinainen logiikka on handlerissa.
    public class TrustedBorrowerRequirement : IAuthorizationRequirement
    {
    }
}