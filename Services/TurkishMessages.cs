using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.ModelBinding.Metadata;

namespace PatiTakip.Services;

// .NET'in varsayılan doğrulama mesajları İngilizce olduğu için Türkçe karşılıkları burada.
public static class TurkishMessages
{
    // Mesajı belirtilmemiş DataAnnotations niteliklerine Türkçe metin verir.
    public static void Apply(ValidationAttribute a)
    {
        if (a.ErrorMessage != null || a.ErrorMessageResourceName != null)
            return;
        a.ErrorMessage = a switch
        {
            RequiredAttribute => "{0} alanı zorunludur.",
            StringLengthAttribute => "{0} en fazla {1} karakter olmalıdır.",
            RangeAttribute => "{0} {1} ile {2} arasında olmalıdır.",
            EmailAddressAttribute => "{0} geçerli bir e-posta adresi olmalıdır.",
            PhoneAttribute => "{0} geçerli bir telefon numarası olmalıdır.",
            RegularExpressionAttribute => "{0} geçerli bir biçimde değil.",
            MinLengthAttribute => "{0} için en az {1} seçim yapın.",
            _ => null,
        };
    }

    // MVC model doğrulaması (web formları ve REST API) için aynı çeviri.
    public class MetadataProvider : IValidationMetadataProvider
    {
        public void CreateValidationMetadata(ValidationMetadataProviderContext context)
        {
            foreach (var item in context.ValidationMetadata.ValidatorMetadata)
                if (item is ValidationAttribute a)
                    Apply(a);
        }
    }

    // "Değer geçersiz" gibi model bağlama hataları.
    public static void ConfigureBinding(DefaultModelBindingMessageProvider p)
    {
        p.SetValueMustNotBeNullAccessor(x => $"{x} alanı zorunludur.");
        p.SetMissingBindRequiredValueAccessor(x => $"{x} alanı zorunludur.");
        p.SetMissingKeyOrValueAccessor(() => "Bir değer gereklidir.");
        p.SetAttemptedValueIsInvalidAccessor((v, f) => $"'{v}' değeri {f} alanı için geçersiz.");
        p.SetUnknownValueIsInvalidAccessor(f => $"{f} alanı için girilen değer geçersiz.");
        p.SetValueIsInvalidAccessor(v => $"'{v}' değeri geçersiz.");
        p.SetValueMustBeANumberAccessor(f => $"{f} alanı sayı olmalıdır.");
        p.SetNonPropertyAttemptedValueIsInvalidAccessor(v => $"'{v}' değeri geçersiz.");
        p.SetNonPropertyUnknownValueIsInvalidAccessor(() => "Girilen değer geçersiz.");
        p.SetNonPropertyValueMustBeANumberAccessor(() => "Sayı girmelisiniz.");
    }
}

// Kayıt sayfasında görünen Identity hata metinleri.
public class TurkishIdentityErrors : IdentityErrorDescriber
{
    public override IdentityError DefaultError() => new() { Code = nameof(DefaultError), Description = "Bilinmeyen bir hata oluştu." };
    public override IdentityError DuplicateEmail(string email) => new() { Code = nameof(DuplicateEmail), Description = $"'{email}' e-postası zaten kayıtlı." };
    public override IdentityError DuplicateUserName(string userName) => new() { Code = nameof(DuplicateUserName), Description = $"'{userName}' e-postası zaten kayıtlı." };
    public override IdentityError InvalidEmail(string? email) => new() { Code = nameof(InvalidEmail), Description = "Geçerli bir e-posta adresi girin." };
    public override IdentityError InvalidUserName(string? userName) => new() { Code = nameof(InvalidUserName), Description = "E-posta adresi geçersiz." };
    public override IdentityError PasswordTooShort(int length) => new() { Code = nameof(PasswordTooShort), Description = $"Şifre en az {length} karakter olmalıdır." };
    public override IdentityError PasswordRequiresDigit() => new() { Code = nameof(PasswordRequiresDigit), Description = "Şifre en az bir rakam içermelidir." };
    public override IdentityError PasswordRequiresLower() => new() { Code = nameof(PasswordRequiresLower), Description = "Şifre en az bir küçük harf içermelidir." };
    public override IdentityError PasswordRequiresUpper() => new() { Code = nameof(PasswordRequiresUpper), Description = "Şifre en az bir büyük harf içermelidir." };
    public override IdentityError PasswordRequiresNonAlphanumeric() => new() { Code = nameof(PasswordRequiresNonAlphanumeric), Description = "Şifre en az bir özel karakter içermelidir." };
    public override IdentityError PasswordMismatch() => new() { Code = nameof(PasswordMismatch), Description = "Şifre hatalı." };
}
