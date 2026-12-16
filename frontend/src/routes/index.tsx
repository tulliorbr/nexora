import { createFileRoute } from '@tanstack/react-router'
import { ApiStatus } from '@/features/system/api-status'

export const Route = createFileRoute('/')({
  component: HomePage,
})

function HomePage() {
  return (
    <section aria-labelledby="home-title" className="space-y-6">
      <div className="space-y-2">
        <h1 id="home-title" className="text-3xl font-semibold tracking-tight">
          Nexora
        </h1>
        <p className="max-w-prose text-muted-foreground">
          Gestão de organizações, membros, equipes e permissões. Fundação do projeto (M0): as funcionalidades
          chegam a partir do M1.
        </p>
      </div>
      <ApiStatus />
    </section>
  )
}
