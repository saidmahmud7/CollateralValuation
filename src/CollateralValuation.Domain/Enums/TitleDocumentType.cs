namespace CollateralValuation.Domain.Enums;

public enum TitleDocumentType
{
    SalePurchaseAgreement = 1,        // Договор купли-продажи (ДКП)
    DonationAgreement = 2,            // Договор дарения
    ExchangeAgreement = 3,            // Договор мены
    SharedConstructionAgreement = 4,  // ДДУ
    LifeAnnuityAgreement = 5,         // Договор пожизненного содержания с иждивением (рента)
    PropertyDivisionAgreement = 6,    // Соглашение о разделе имущества
    InheritanceByLaw = 7,             // Свидетельство о праве на наследство по закону
    InheritanceByWill = 8,            // Свидетельство о праве на наследство по завещанию
    PrivatizationAgreement = 9,       // Договор приватизации
    AuthorityDecision = 10,           // Решение (постановление) уполномоченного органа
    CourtDecision = 11,               // Решение суда, вступившее в законную силу
    CourtApprovedSettlement = 12      // Мировое соглашение, утверждённое судом
}