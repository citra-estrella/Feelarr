using System;
using Microsoft.AspNetCore.Mvc;

namespace Feelarr.Http.REST.Attributes
{
    [AttributeUsage(AttributeTargets.Method)]
    public class RestPostByIdAttribute : HttpPostAttribute
    {
    }
}
