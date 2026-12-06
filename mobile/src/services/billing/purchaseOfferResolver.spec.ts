import { classifyBillingPeriod, matchSubscriptionOffer, resolvePlayOfferForPlan } from './purchaseOfferResolver';
import type { BillingLocalizedProduct } from './billingTypes';

function product(partial: Partial<BillingLocalizedProduct> & Pick<BillingLocalizedProduct, 'productId' | 'kind'>): BillingLocalizedProduct {
  return {
    title: 'Plan',
    description: '',
    displayPrice: '$9.99',
    currency: 'USD',
    periodLabel: null,
    offers: [],
    raw: {} as BillingLocalizedProduct['raw'],
    ...partial,
  };
}

describe('purchaseOfferResolver', () => {
  it('resolves one-time products without an offer token', () => {
    const resolved = resolvePlayOfferForPlan(
      [product({ productId: 'growfit_10day', kind: 'in-app', displayPrice: '$4.99' })],
      { productId: 'growfit_10day', kind: 'in-app', basePlanId: null },
    );
    expect(resolved?.displayPrice).toBe('$4.99');
    expect(resolved?.offerToken).toBeNull();
  });

  it('requires an exact base-plan match for subscriptions', () => {
    const catalog = [
      product({
        productId: 'growfit_pro',
        kind: 'subs',
        offers: [
          {
            id: 'monthly',
            basePlanId: 'monthly',
            displayPrice: '$9.99',
            currency: 'USD',
            offerToken: 'token-month',
            periodLabel: '/month',
          },
          {
            id: 'yearly',
            basePlanId: 'yearly',
            displayPrice: '$99.99',
            currency: 'USD',
            offerToken: 'token-year',
            periodLabel: '/year',
          },
        ],
      }),
    ];

    expect(resolvePlayOfferForPlan(catalog, { productId: 'growfit_pro', kind: 'subs', basePlanId: 'yearly' })?.offerToken)
      .toBe('token-year');
    expect(resolvePlayOfferForPlan(catalog, { productId: 'growfit_pro', kind: 'subs', basePlanId: 'missing' }))
      .toBeNull();
  });

  it('rejects ambiguous offers for the same base plan', () => {
    const offers = [
      {
        id: 'trial',
        basePlanId: 'monthly',
        displayPrice: '$0.00',
        currency: 'USD',
        offerToken: 'token-trial',
        periodLabel: '/month',
      },
      {
        id: 'base',
        basePlanId: 'monthly',
        displayPrice: '$9.99',
        currency: 'USD',
        offerToken: 'token-base',
        periodLabel: '/month',
      },
    ];
    expect(matchSubscriptionOffer(product({ productId: 'growfit_pro', kind: 'subs', offers }), 'monthly')).toBeNull();
  });

  it('classifies monthly and yearly periods', () => {
    expect(classifyBillingPeriod('/month', null)).toBe('monthly');
    expect(classifyBillingPeriod('/year', 'annual')).toBe('yearly');
    expect(classifyBillingPeriod(null, 'custom')).toBe('other');
  });
});
