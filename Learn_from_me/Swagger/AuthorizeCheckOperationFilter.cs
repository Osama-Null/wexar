using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.AspNetCore.Authorization;
using Microsoft.OpenApi.Models;
using Swashbuckle.AspNetCore.SwaggerGen;

namespace OvensHug.Swagger
{
    /// <summary>
    /// Operation filter that applies the configured Bearer security scheme to endpoints requiring authorization.
    ///
    /// Endpoints decorated with <see cref="AuthorizeAttribute"/> (including those specifying a policy)
    /// will include a security requirement in the generated OpenAPI document, indicating that clients must
    /// present a valid JWT bearer token via the <c>Authorization</c> header. Endpoints marked with
    /// <see cref="AllowAnonymousAttribute"/> or lacking an <see cref="AuthorizeAttribute"/> remain unsecured in the spec.
    /// </summary>
    public sealed class AuthorizeCheckOperationFilter : IOperationFilter
    {
        public void Apply(OpenApiOperation operation, OperationFilterContext context)
        {
            var methodInfo = context.MethodInfo;
            // Determine whether the endpoint has an Authorize attribute on method or controller
            var hasAuthorize = methodInfo.DeclaringType?.GetCustomAttributes(true).OfType<AuthorizeAttribute>().Any() == true
                               || methodInfo.GetCustomAttributes(true).OfType<AuthorizeAttribute>().Any();
            var hasAllowAnonymous = methodInfo.DeclaringType?.GetCustomAttributes(true).OfType<AllowAnonymousAttribute>().Any() == true
                                    || methodInfo.GetCustomAttributes(true).OfType<AllowAnonymousAttribute>().Any();
            if (hasAuthorize && !hasAllowAnonymous)
            {
                operation.Security ??= new List<OpenApiSecurityRequirement>();
                var scheme = new OpenApiSecurityScheme
                {
                    Reference = new OpenApiReference
                    {
                        Type = ReferenceType.SecurityScheme,
                        Id = "Bearer"
                    }
                };
                var requirement = new OpenApiSecurityRequirement
                {
                    [scheme] = Array.Empty<string>()
                };
                operation.Security.Add(requirement);
            }
        }
    }
}