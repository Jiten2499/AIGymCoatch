import { PublicSiteHeader } from "../../components/PublicSiteHeader";
import { SubscriptionPlans } from "../../components/SubscriptionPlans";

export default function PricingPage() {
  return (
    <div className="flex flex-1 flex-col">
      <PublicSiteHeader />
      <main className="mx-auto flex w-full max-w-6xl flex-1 flex-col px-6 py-10">
        <SubscriptionPlans variant="page" />
      </main>
    </div>
  );
}
